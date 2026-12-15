import { useEffect, useState } from 'react'
import { api, hasToken, setToken } from './api'
import { Spinner } from './components/ui'
import Login from './pages/Login'
import Shell from './pages/Shell'

export default function App() {
  const [user, setUser] = useState(null)
  const [checking, setChecking] = useState(hasToken())

  // If a token is saved, ask the server who we are.
  useEffect(() => {
    if (!hasToken()) return
    api('/auth/me')
      .then(setUser)
      .catch(() => setToken(null))
      .finally(() => setChecking(false))
  }, [])

  // The API helper signals when the token stops working.
  useEffect(() => {
    const onSignedOut = () => setUser(null)
    window.addEventListener('classtrack:signedout', onSignedOut)
    return () => window.removeEventListener('classtrack:signedout', onSignedOut)
  }, [])

  if (checking) {
    return (
      <div className="center-screen">
        <Spinner />
      </div>
    )
  }

  if (!user) {
    return (
      <Login
        onSignedIn={(signedInUser, token) => {
          setToken(token)
          setUser(signedInUser)
        }}
      />
    )
  }

  return (
    <Shell
      user={user}
      onSignOut={() => {
        setToken(null)
        setUser(null)
      }}
    />
  )
}
