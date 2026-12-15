// Small helper for calling the ClassTrack API.
// The sign-in token is kept in localStorage so a page refresh keeps you signed in.
const TOKEN_KEY = 'classtrack.token'

let token = null
try {
  token = localStorage.getItem(TOKEN_KEY)
} catch {
  token = null
}

export function setToken(value) {
  token = value
  try {
    if (value) localStorage.setItem(TOKEN_KEY, value)
    else localStorage.removeItem(TOKEN_KEY)
  } catch {
    // Storage can be unavailable (private mode); the token then lives only in memory.
  }
}

export function hasToken() {
  return Boolean(token)
}

export class ApiError extends Error {
  constructor(message, status, details = []) {
    super(message)
    this.status = status
    this.details = details
  }

  // Turns [{ field, message }] into { field: message } for forms.
  fieldErrors() {
    const result = {}
    for (const d of this.details) result[d.field] = d.message
    return result
  }
}

export async function api(path, { method = 'GET', body } = {}) {
  const headers = {}
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (token) headers.Authorization = `Bearer ${token}`

  let response
  try {
    response = await fetch(`/api/v1${path}`, {
      method,
      headers,
      body: body !== undefined ? JSON.stringify(body) : undefined,
    })
  } catch {
    throw new ApiError('Cannot reach the server. Is the API running?', 0)
  }

  let json = null
  try {
    json = await response.json()
  } catch {
    json = null
  }

  // An expired or invalid token: sign out everywhere.
  if (response.status === 401 && path !== '/auth/login') {
    setToken(null)
    window.dispatchEvent(new Event('classtrack:signedout'))
  }

  if (!response.ok || json?.success === false) {
    const error = json?.error
    throw new ApiError(
      error?.message || json?.title || `Request failed (${response.status}).`,
      response.status,
      error?.details || [],
    )
  }

  return json?.data
}

// Shows a short message at the bottom of the screen.
export function notify(message, kind = 'success') {
  window.dispatchEvent(new CustomEvent('classtrack:toast', { detail: { message, kind } }))
}

export function formatDate(iso) {
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
}

// "in 3 days", "2 hours ago"
export function relativeTime(iso) {
  const diffMs = new Date(iso).getTime() - Date.now()
  const rtf = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' })
  const minutes = Math.round(diffMs / 60000)
  if (Math.abs(minutes) < 60) return rtf.format(minutes, 'minute')
  const hours = Math.round(minutes / 60)
  if (Math.abs(hours) < 48) return rtf.format(hours, 'hour')
  return rtf.format(Math.round(hours / 24), 'day')
}

// Value for <input type="datetime-local"> from an ISO date (local time).
export function toLocalInput(iso) {
  const d = new Date(iso)
  const pad = (n) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}
