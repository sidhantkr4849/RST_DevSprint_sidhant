# Database schema

This describes the EF Core entity model. **A generated migration has not yet been checked in**, because the Windows application-control policy blocked EF's design-time assembly load. Therefore this is the model intended for the first migration, not a claim that a database has been migrated.

```mermaid
erDiagram
  ASPNET_USERS ||--o{ SUBJECTS : creates
  ASPNET_USERS ||--o{ QUESTIONS : creates
  ASPNET_USERS ||--o{ EXAMINATIONS : owns
  SUBJECTS ||--o{ QUESTIONS : groups
  SUBJECTS ||--o{ EXAMINATIONS : categorizes
  EXAMINATIONS ||--o{ EXAMINATION_QUESTIONS : contains
  QUESTIONS ||--o{ EXAMINATION_QUESTIONS : selected
  EXAMINATIONS ||--o{ EXAMINATION_ASSIGNMENTS : assigns
  ASPNET_USERS ||--o{ EXAMINATION_ASSIGNMENTS : student
  EXAMINATIONS ||--o{ EXAMINATION_ATTEMPTS : attempted
  ASPNET_USERS ||--o{ EXAMINATION_ATTEMPTS : starts
  EXAMINATION_ATTEMPTS ||--o{ STUDENT_ANSWERS : stores
  QUESTIONS ||--o{ STUDENT_ANSWERS : answered
  EXAMINATION_ATTEMPTS ||--o| EXAMINATION_RESULTS : finalizes
  EXAMINATION_ATTEMPTS ||--o{ MONITORING_EVENTS : records
  ASPNET_USERS { string Id PK }
  SUBJECTS { uuid Id PK string Name UK string CreatedById FK }
  QUESTIONS { uuid Id PK uuid SubjectId FK string CreatedById FK int CorrectOption decimal Marks }
  EXAMINATIONS { uuid Id PK string ExaminerId FK uuid SubjectId FK timestamptz StartsAtUtc timestamptz EndsAtUtc }
  EXAMINATION_QUESTIONS { uuid ExaminationId PK uuid QuestionId PK int Position decimal Marks }
  EXAMINATION_ASSIGNMENTS { uuid ExaminationId PK string StudentId PK }
  EXAMINATION_ATTEMPTS { uuid Id PK uuid ExaminationId FK string StudentId FK timestamptz EffectiveDeadlineUtc int Status }
  STUDENT_ANSWERS { uuid AttemptId PK uuid QuestionId PK int SelectedOption }
  EXAMINATION_RESULTS { uuid AttemptId PK decimal MarksObtained decimal TotalMarks decimal Percentage bool Passed }
  MONITORING_EVENTS { uuid Id PK uuid AttemptId FK long Sequence string EventType }
```

Important configured constraints/indexes: unique subject name; question correct option check is 1 through 4; question subject/difficulty index; examination publication/schedule index; composite keys for examination-question, assignment, and saved answer; unique attempt per student/exam; result primary key on attempt; unique monitoring event sequence per attempt.
