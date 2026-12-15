const base = import.meta.env.VITE_API_BASE_URL || 'https://localhost:7001';

export async function api(path, { token, ...options } = {}) {
  const response = await fetch(`${base}${path}`, {
    ...options,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}), ...options.headers },
  });
  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    throw new Error(body.error || body.title || `Request failed (${response.status})`);
  }
  if (response.status === 204) return null;
  return response.json();
}
