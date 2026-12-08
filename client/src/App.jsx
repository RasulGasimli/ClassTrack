import { useEffect, useState } from 'react'

// Temporary start page: checks that React can reach the API and the database.
// It is replaced by the login page in task 9.
export default function App() {
  const [status, setStatus] = useState('Checking...')

  useEffect(() => {
    fetch('/health')
      .then((res) => res.text())
      .then((text) => setStatus(text))
      .catch(() => setStatus('API not reachable. Is "dotnet run" running?'))
  }, [])

  const healthy = status === 'Healthy'

  return (
    <main style={{ fontFamily: 'Arial, sans-serif', maxWidth: 600, margin: '60px auto', padding: 24 }}>
      <h1>ClassTrack</h1>
      <p>
        Backend status:{' '}
        <strong style={{ color: healthy ? '#187342' : '#b3261e' }}>{status}</strong>
      </p>
    </main>
  )
}
