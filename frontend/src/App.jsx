import { useEffect, useMemo, useRef, useState } from 'react';
import { api } from './services/api';

const roleNavigation = (role) => role === 'STUDENT'
  ? [['overview', 'Overview'], ['exams', 'My examinations'], ['results', 'Results']]
  : role === 'EXAMINER'
    ? [['overview', 'Overview'], ['exams', 'Examinations'], ['questions', 'Question bank']]
    : [['overview', 'Overview'], ['users', 'User management'], ['subjects', 'Subjects'], ['questions', 'Question bank']];

export default function App() {
  const [session, setSession] = useState(() => JSON.parse(localStorage.getItem('session') || 'null'));
  const [view, setView] = useState('overview');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [subjects, setSubjects] = useState([]);
  const [exams, setExams] = useState([]);
  const [activeAttempts, setActiveAttempts] = useState([]);
  const [results, setResults] = useState([]);
  const [questions, setQuestions] = useState([]);
  const [users, setUsers] = useState([]);
  const [activeAttempt, setActiveAttempt] = useState(null);
  const [remaining, setRemaining] = useState(null);
  const [savingId, setSavingId] = useState('');
  const [unsaved, setUnsaved] = useState({});
  const [submitting, setSubmitting] = useState(false);
  const seqRef = useRef(0);

  const role = useMemo(() => session?.roles?.[0] || 'STUDENT', [session]);
  const token = session?.accessToken;
  const navigation = roleNavigation(role);

  useEffect(() => {
    if (!session) return;
    setError('');
    Promise.all([
      api('/api/subjects?page=1&pageSize=100', { token }),
      api('/api/examinations', { token }),
      role === 'STUDENT' ? api('/api/attempts/mine', { token }) : Promise.resolve([]),
      role === 'STUDENT' && view === 'results' ? api('/api/results/me', { token }) : Promise.resolve(results),
      (role === 'EXAMINER' || role === 'ADMINISTRATOR') && view === 'questions' ? api('/api/questions?page=1&pageSize=100', { token }) : Promise.resolve(questions),
      role === 'ADMINISTRATOR' && view === 'users' ? api('/api/users?page=1&pageSize=100', { token }) : Promise.resolve(users),
    ]).then(([subjectData, examData, attemptData, resultData, questionData, userData]) => {
      setSubjects(subjectData.items || []); setExams(examData || []); setActiveAttempts(attemptData || []);
      setResults(resultData || []); setQuestions(questionData.items || []); setUsers(userData.items || []);
    }).catch(e => setError(e.message));
  }, [session, role, view]);

  useEffect(() => {
    if (!activeAttempt) { setRemaining(null); return; }
    const initialSeconds = Math.max(0, (new Date(activeAttempt.effectiveDeadlineUtc).getTime() - new Date(activeAttempt.serverTimeUtc).getTime()) / 1000);
    const started = performance.now();
    const tick = () => setRemaining(Math.max(0, Math.ceil(initialSeconds - (performance.now() - started) / 1000)));
    tick(); const timer = window.setInterval(tick, 1000); return () => window.clearInterval(timer);
  }, [activeAttempt?.id, activeAttempt?.effectiveDeadlineUtc, activeAttempt?.serverTimeUtc]);

  useEffect(() => {
    if (remaining === 0 && activeAttempt?.status === 'InProgress') refreshAttempt();
  }, [remaining]);

  useEffect(() => {
    if (!activeAttempt || activeAttempt.status !== 'InProgress') return;
    const key = `event-seq-${activeAttempt.id}`;
    const send = (eventType, metadata = '') => {
      seqRef.current = Math.max(seqRef.current, Number(sessionStorage.getItem(key) || 0)) + 1;
      sessionStorage.setItem(key, String(seqRef.current));
      api(`/api/attempts/${activeAttempt.id}/monitoring`, { token, method: 'POST', body: JSON.stringify({ eventType, sequence: seqRef.current, metadata }) }).catch(() => {});
    };
    const visibility = () => send(document.hidden ? 'visibility_hidden' : 'visibility_visible');
    const blur = () => send('window_blur'); const focus = () => send('window_focus');
    const fullscreen = () => { if (!document.fullscreenElement) send('fullscreen_exit'); };
    const copy = (e) => { e.preventDefault(); send('copy'); };
    const paste = (e) => { e.preventDefault(); send('paste'); };
    const context = (e) => { e.preventDefault(); send('context_menu'); };
    document.addEventListener('visibilitychange', visibility); document.addEventListener('fullscreenchange', fullscreen);
    window.addEventListener('blur', blur); window.addEventListener('focus', focus);
    document.addEventListener('copy', copy); document.addEventListener('paste', paste); document.addEventListener('contextmenu', context);
    return () => {
      document.removeEventListener('visibilitychange', visibility); document.removeEventListener('fullscreenchange', fullscreen);
      window.removeEventListener('blur', blur); window.removeEventListener('focus', focus);
      document.removeEventListener('copy', copy); document.removeEventListener('paste', paste); document.removeEventListener('contextmenu', context);
    };
  }, [activeAttempt?.id, activeAttempt?.status, token]);

  async function login(event) {
    event.preventDefault(); setBusy(true); setError('');
    const form = new FormData(event.currentTarget);
    try {
      const data = await api('/api/auth/login', { method: 'POST', body: JSON.stringify({ email: form.get('email'), password: form.get('password') }) });
      localStorage.setItem('session', JSON.stringify(data)); setSession(data);
    } catch (e) { setError(e.message); } finally { setBusy(false); }
  }
  function logout() { localStorage.removeItem('session'); setSession(null); setActiveAttempt(null); setView('overview'); }

  async function startOrResume(exam) {
    setError(''); setBusy(true);
    try {
      if (!activeAttempts.some(a => a.examinationId === exam.id && a.status === 'InProgress') && !window.confirm(`${exam.instructions || 'Please check your scheduled time and choose one option for each question.'}\n\nThe server controls the deadline. Start now?`)) return;
      const current = activeAttempts.find(a => a.examinationId === exam.id && a.status === 'InProgress');
      const attempt = current ? await api(`/api/attempts/${current.id}`, { token }) : await api(`/api/examinations/${exam.id}/attempts`, { token, method: 'POST' });
      setActiveAttempt(attempt); setView('taking'); setUnsaved({});
    } catch (e) { setError(e.message); } finally { setBusy(false); }
  }

  async function saveAnswer(questionId, selectedOption) {
    setActiveAttempt(current => ({ ...current, questions: current.questions.map(q => q.id === questionId ? { ...q, selectedOption } : q) }));
    setSavingId(questionId); setUnsaved(prev => ({ ...prev, [questionId]: 'saving' })); setError('');
    try {
      await api(`/api/attempts/${activeAttempt.id}/answers/${questionId}`, { token, method: 'PUT', body: JSON.stringify({ selectedOption }) });
      setUnsaved(prev => ({ ...prev, [questionId]: '' }));
    } catch (e) { setUnsaved(prev => ({ ...prev, [questionId]: 'failed' })); setError(`Answer not confirmed as saved. Retry before submitting. ${e.message}`); }
    finally { setSavingId(''); }
  }

  async function refreshAttempt() {
    if (!activeAttempt) return;
    try { const latest = await api(`/api/attempts/${activeAttempt.id}`, { token }); setActiveAttempt(latest); if (latest.status !== 'InProgress') setView('submitted'); }
    catch (e) { setError(e.message); }
  }

  async function submitAttempt() {
    if (!activeAttempt || Object.values(unsaved).some(x => x === 'failed' || x === 'saving')) return;
    if (!window.confirm('Submit your examination now? You cannot change your answers after submission.')) return;
    setSubmitting(true); setError('');
    try { await api(`/api/attempts/${activeAttempt.id}/submit`, { token, method: 'POST' }); await refreshAttempt(); }
    catch (e) { setError(e.message); } finally { setSubmitting(false); }
  }

  if (!session) return <main className="login-shell"><div className="brand-mark">E<span>.</span></div><div className="login-copy"><p className="eyebrow">EXAMSPHERE · ASSESSMENT PLATFORM</p><h1>Make every<br/>assessment count.</h1><p className="muted">One calm, reliable place to prepare, take exams, and understand your progress.</p><div className="trust-row"><span>● Secure sign in</span><span>● Server timed</span><span>● Autosave ready</span></div></div><form className="login-card" onSubmit={login}><div><p className="eyebrow">WELCOME BACK</p><h2>Sign in to continue</h2></div><label>Email address<input name="email" type="email" placeholder="you@school.edu" required autoComplete="username" /></label><label>Password<input name="password" type="password" placeholder="Your password" required autoComplete="current-password" /></label>{error && <p className="error" role="alert">{error}</p>}<button className="primary" disabled={busy}>{busy ? 'Signing in…' : 'Sign in'} <span>→</span></button><p className="fine">Accounts are provisioned by your ExamSphere administrator.</p></form></main>;

  const answeredCount = activeAttempt?.questions.filter(q => q.selectedOption !== null).length || 0;
  return <div className="app-shell"><aside className="sidebar"><a className="brand" href="#top"><span className="brand-mark small">E<span>.</span></span> ExamSphere</a><div className="workspace-label">WORKSPACE</div><nav>{navigation.map(([key, label]) => <button key={key} className={view === key ? 'nav-item active' : 'nav-item'} onClick={() => { if (activeAttempt?.status === 'InProgress' && view === 'taking') return; setView(key); setError(''); }}><span className="nav-dot" />{label}</button>)}</nav><div className="sidebar-bottom"><div className="support-box"><span className="support-icon">?</span><div><b>Need a hand?</b><small>Contact your administrator</small></div></div><button className="profile" onClick={logout}><span className="avatar">{session.displayName?.slice(0,1) || 'U'}</span><span><b>{session.displayName}</b><small>{role.toLowerCase()}</small></span><span className="logout">↗</span></button></div></aside><main className="main-area"><header className="topbar"><div className="crumb">Workspace <span>/</span> <b>{view === 'taking' ? 'Active examination' : view === 'submitted' ? 'Submission complete' : navigation.find(([key]) => key === view)?.[1] || 'Overview'}</b></div><div className="top-actions"><span className="today">Your learning space</span><span className="avatar tiny">{session.displayName?.slice(0,1) || 'U'}</span></div></header><section className="content">
    {error && <div className="notice error" role="alert">{error}</div>}
    {view === 'taking' && activeAttempt && <div className="exam-workspace"><div className="exam-topline"><div><p className="eyebrow">EXAM IN PROGRESS</p><h1>Stay focused. You’ve got this.</h1></div><div className={`exam-clock ${remaining < 300 ? 'urgent' : ''}`}><span>TIME REMAINING</span><b>{String(Math.floor(remaining / 3600)).padStart(2,'0')}:{String(Math.floor((remaining % 3600)/60)).padStart(2,'0')}:{String(remaining % 60).padStart(2,'0')}</b><small>Server deadline</small></div></div><div className="monitoring-note">This session records focus, visibility, and clipboard activity as review signals. These events alone do not determine your result.</div><div className="exam-grid"><aside className="question-rail"><b>QUESTIONS <span>{answeredCount}/{activeAttempt.questions.length}</span></b><div className="question-map">{activeAttempt.questions.map((q,i)=><button key={q.id} className={`${q.selectedOption ? 'answered' : ''} ${unsaved[q.id] === 'failed' ? 'save-failed' : ''}`} onClick={()=>document.getElementById(`q-${i}`)?.scrollIntoView({behavior:'smooth',block:'center'})} aria-label={`Question ${i+1}, ${q.selectedOption ? 'answered':'unanswered'}`}>{i+1}</button>)}</div><small><i className="dot-answered"/> Answered <i className="dot-unanswered"/> Unanswered</small></aside><div className="question-list">{activeAttempt.questions.map((q,i)=><article className="question-card" id={`q-${i}`} key={q.id}><div className="question-meta"><span>QUESTION {String(i+1).padStart(2,'0')}</span><span>{q.selectedOption ? 'Answered' : 'Not answered'}</span></div><h2>{q.text}</h2><div className="option-list">{[q.optionA,q.optionB,q.optionC,q.optionD].map((option,index)=><label key={index} className={`option ${q.selectedOption === index+1 ? 'selected' : ''}`}><input type="radio" name={q.id} checked={q.selectedOption === index+1} disabled={!!savingId} onChange={()=>saveAnswer(q.id,index+1)} /><span className="option-letter">{String.fromCharCode(65+index)}</span><span>{option}</span></label>)}</div><div className="save-status" aria-live="polite">{unsaved[q.id] === 'saving' ? 'Saving answer…' : unsaved[q.id] === 'failed' ? <button className="text-button" onClick={()=>saveAnswer(q.id,q.selectedOption)}>Save failed · Retry</button> : q.selectedOption ? 'Answer saved' : 'Choose one answer'}</div></article>)}<div className="submit-bar"><span>{answeredCount} of {activeAttempt.questions.length} answered</span><button className="primary submit-button" disabled={submitting || !!savingId || Object.values(unsaved).includes('failed') || remaining === 0} onClick={submitAttempt}>{submitting ? 'Submitting…' : 'Submit examination'} <span>→</span></button></div></div></div></div>}
    {view === 'submitted' && <div className="panel completion-panel"><span className="completion-icon">✓</span><p className="eyebrow">SUBMISSION RECEIVED</p><h1>Your attempt is finalized.</h1><p className="muted">Answers and the result were recorded by the server. Your score appears in Results after the examiner publishes it.</p><button className="primary" onClick={()=>{setActiveAttempt(null);setView('exams');}}>Back to examinations <span>→</span></button></div>}
    {view === 'exams' && <><div className="welcome-row"><div><p className="eyebrow">ASSESSMENT SCHEDULE</p><h1>{role === 'STUDENT' ? 'Your examinations' : 'Managed examinations'}</h1><p className="muted">Times and availability are enforced by the server.</p></div><div className="status-pill"><i/> {exams.length} scheduled</div></div><div className="exam-list">{exams.map(exam=>{const attempt=activeAttempts.find(a=>a.examinationId===exam.id);return <article className="panel exam-list-card" key={exam.id}><div className="exam-list-icon">◇</div><div className="exam-info"><span className="eyebrow">{exam.availability.toUpperCase()} · {exam.totalMarks} MARKS</span><h2>{exam.title}</h2><p>{exam.description || 'No description provided.'}</p>{exam.instructions && <p className="exam-instructions">Instructions: {exam.instructions}</p>}<small>{new Date(exam.startsAtUtc).toLocaleString()} – {new Date(exam.endsAtUtc).toLocaleString()} {exam.durationMinutes ? `· ${exam.durationMinutes} min` : ''}</small></div><div className="exam-action">{attempt?.status === 'InProgress' ? <button className="primary" disabled={busy} onClick={()=>startOrResume(exam)}>Resume <span>→</span></button> : attempt?.status ? <span className="status-pill">{attempt.status}</span> : exam.availability === 'Available' && role === 'STUDENT' ? <button className="primary" disabled={busy} onClick={()=>startOrResume(exam)}>Start exam <span>→</span></button> : <span className="status-pill">{exam.availability}</span>}</div></article>;})}{!exams.length&&<div className="empty-state panel"><span>◈</span><b>No examinations available</b><p>Assigned exams will appear here when scheduled.</p></div>}</div></>}
    {view === 'results' && <><div className="welcome-row"><div><p className="eyebrow">YOUR PERFORMANCE</p><h1>Results</h1><p className="muted">Published results for your completed examinations.</p></div></div><div className="data-panel">{results.length ? results.map(r=><div className="data-row" key={r.attemptId}><div><b>{r.examinationTitle}</b><small>{new Date(r.submittedAtUtc).toLocaleString()}</small></div><strong>{r.marksObtained} / {r.totalMarks}</strong><span className={r.passed?'pass-tag':'fail-tag'}>{r.passed?'Passed':'Not passed'} · {r.percentage}%</span></div>) : <div className="empty-state"><span>◈</span><b>No published results yet</b><p>Completed exam results appear after publication.</p></div>}</div></>}
    {view === 'questions' && <><div className="welcome-row"><div><p className="eyebrow">QUESTION BANK</p><h1>Questions</h1><p className="muted">Staff view of question records.</p></div></div><div className="data-panel">{questions.map(q=><div className="data-row" key={q.id}><div><b>{q.text}</b><small>{q.difficulty} · {q.marks} marks</small></div><span>{q.optionA} · {q.optionB} · {q.optionC} · {q.optionD}</span></div>)}{!questions.length&&<div className="empty-state"><b>No questions found</b></div>}</div></>}
    {view === 'users' && <><div className="welcome-row"><div><p className="eyebrow">ACCOUNT DIRECTORY</p><h1>User management</h1><p className="muted">Administrator view.</p></div></div><div className="data-panel">{users.map(u=><div className="data-row" key={u.id}><div><b>{u.displayName}</b><small>{u.email}</small></div><span>{u.roles.join(', ')}</span><span className={u.isActive?'pass-tag':'fail-tag'}>{u.isActive?'Active':'Inactive'}</span></div>)}</div></>}
    {view === 'subjects' && <><div className="welcome-row"><div><p className="eyebrow">SUBJECT LIBRARY</p><h1>Subjects</h1><p className="muted">Subjects connected to your workspace.</p></div></div><div className="data-panel">{subjects.map(s=><div className="data-row" key={s.id}><div><b>{s.name}</b><small>{s.description || '—'}</small></div></div>)}</div></>}
    {view === 'overview' && <><div className="welcome-row"><div><p className="eyebrow">{new Date().toLocaleDateString(undefined,{weekday:'long',month:'long',day:'numeric'}).toUpperCase()}</p><h1>Good to see you, {session.displayName?.split(' ')[0] || 'there'}.</h1><p className="muted">Your schedules, resources, and results in one place.</p></div><div className="status-pill"><i/> API connected</div></div><div className="hero-card"><div className="hero-content"><span className="hero-kicker">YOUR EXAMSPHERE WORKSPACE</span><h2>Focused on what<br/>you’re here to do.</h2><p>Schedules, learning materials, and results come together in one dependable place.</p><button className="hero-button" onClick={()=>setView(role==='STUDENT'?'exams':role==='ADMINISTRATOR'?'users':'exams')}>{role==='STUDENT'?'View my examinations':'Explore workspace'} <span>→</span></button></div><div className="hero-art" aria-hidden="true"><div className="orbit orbit-one"/><div className="orbit orbit-two"/><div className="paper"><div className="paper-top"><i/><i/><i/></div><b>ASSESSMENT</b><div className="paper-line long"/><div className="paper-line"/><div className="check-row"><span>✓</span><div/><strong>READY</strong></div><div className="paper-line short"/></div><div className="art-spark">✳</div></div></div><div className="section-heading"><div><p className="eyebrow">AT A GLANCE</p><h2>{role==='STUDENT'?'Your learning overview':'Workspace overview'}</h2></div><span className="live-tag"><i/> Live workspace data</span></div><div className="metric-grid"><article className="metric-card"><div className="metric-label">Examinations <span className="metric-symbol blue">◈</span></div><div className="metric-value">{exams.length}</div><div className="metric-foot">From your authorized workspace</div></article><article className="metric-card"><div className="metric-label">Subjects <span className="metric-symbol green">◎</span></div><div className="metric-value">{subjects.length}</div><div className="metric-foot">Connected to your workspace</div></article><article className="metric-card"><div className="metric-label">Active attempts <span className="metric-symbol gold">✦</span></div><div className="metric-value">{activeAttempts.length}</div><div className="metric-foot">Saved on the server</div></article></div><div className="lower-grid"><article className="panel"><div className="panel-heading"><div><p className="eyebrow">SUBJECT LIBRARY</p><h3>Explore subjects</h3></div><button className="text-button" onClick={()=>setView('subjects')}>See all <span>→</span></button></div>{subjects.length?<div className="subject-list">{subjects.slice(0,4).map((s,i)=><div className="subject-row" key={s.id}><span className={`subject-icon tone-${i%4}`}>{['✳','◌','⌘','◇'][i%4]}</span><span><b>{s.name}</b><small>{s.description||'Learning and assessment'}</small></span><span className="row-arrow">↗</span></div>)}</div>:<div className="empty-state"><span>◈</span><b>No subjects yet</b><p>Subjects appear here once added.</p></div>}</article><article className="panel note-panel"><div className="note-icon">✦</div><p className="eyebrow">A NOTE FOR YOU</p><h3>Good preparation<br/>starts with a clear plan.</h3><p className="muted">Check the schedule and instructions before each assessment. Your answers are saved as you work.</p><div className="note-rule"/><small>ExamSphere · Built for focused learning</small></article></div><footer>© {new Date().getFullYear()} ExamSphere <span>Assessment, clearly.</span></footer></>}
    </section></main></div>;
}
