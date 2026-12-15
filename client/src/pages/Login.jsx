import { useState } from 'react'
import { api, ApiError } from '../api'
import { Field } from '../components/ui'

const DEMO = [
  { label: 'Teacher demo', email: 'leyla@classtrack.local' },
  { label: 'Student demo', email: 'nigar@classtrack.local' },
]

// UC-1: sign in.
export default function Login({ onSignedIn }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState({})
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit(e) {
    e.preventDefault()
    setBusy(true)
    setErrors({})
    setMessage('')
    try {
      const data = await api('/auth/login', { method: 'POST', body: { email, password } })
      onSignedIn(data.user, data.token)
    } catch (err) {
      if (err instanceof ApiError && err.details.length) setErrors(err.fieldErrors())
      else setMessage(err.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="login-screen">
      <div className="login-art" aria-hidden="true">
        <div className="brand brand-large">
          <span className="brand-mark">CT</span>
          <span>ClassTrack</span>
        </div>
        <p className="login-pitch">Groups, problems, homework and progress — in one place.</p>
        <ul className="login-points">
          <li>Assign problem sets with deadlines</li>
          <li>Students tick off what they solved</li>
          <li>See who is ahead and who needs help</li>
        </ul>
      </div>

      <form className="login-card" onSubmit={submit} noValidate>
        <h1>Sign in</h1>
        <p className="muted">Use your ClassTrack account.</p>

        {message && <div className="alert alert-error">{message}</div>}

        <Field label="Email" error={errors.email}>
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="username" autoFocus />
        </Field>
        <Field label="Password" error={errors.password}>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
          />
        </Field>

        <button className="btn btn-primary btn-block" disabled={busy}>
          {busy ? 'Signing in…' : 'Sign in'}
        </button>

        <div className="demo-accounts">
          <span className="muted small">Demo accounts (password Demo123!):</span>
          <div className="demo-buttons">
            {DEMO.map((d) => (
              <button
                key={d.email}
                type="button"
                className="btn btn-small btn-ghost"
                onClick={() => {
                  setEmail(d.email)
                  setPassword('Demo123!')
                }}
              >
                {d.label}
              </button>
            ))}
          </div>
        </div>
      </form>
    </div>
  )
}
