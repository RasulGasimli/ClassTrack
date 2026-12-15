import { useCallback, useEffect, useState } from 'react'
import { api, formatDate, notify } from '../api'
import { ErrorBox, PageHeader, Spinner } from '../components/ui'

const CATEGORY_LABELS = { system: 'System', security: 'Security', business: 'Business', ai: 'AI' }

// FR-12: live metrics with thresholds, recent alerts and demo triggers.
export default function TeacherMonitoring() {
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)
  const [busy, setBusy] = useState('')

  const load = useCallback(async () => {
    try {
      setData(await api('/monitoring/metrics'))
      setError(null)
    } catch (err) {
      setError(err)
    }
  }, [])

  // Refresh every 5 seconds while the page is open.
  useEffect(() => {
    load()
    const timer = setInterval(load, 5000)
    return () => clearInterval(timer)
  }, [load])

  async function action(name, fn) {
    setBusy(name)
    try {
      await fn()
    } catch (err) {
      notify(err.message, 'error')
    } finally {
      setBusy('')
      load()
    }
  }

  const testAlert = () =>
    action('test', async () => {
      await api('/monitoring/test-alert', { method: 'POST' })
      notify('Test alert sent — check Telegram.')
    })

  const toggleAiOutage = () =>
    action('ai', async () => {
      const result = await api('/monitoring/simulate/ai-outage', {
        method: 'POST',
        body: { enabled: !data.aiOutageSimulated },
      })
      notify(result.aiOutageSimulated ? 'AI outage simulation ON.' : 'AI outage simulation OFF.')
    })

  const serverErrors = () =>
    action('errors', async () => {
      for (let i = 0; i < 5; i++) {
        await api('/monitoring/simulate/server-error', { method: 'POST' }).catch(() => null)
      }
      notify('5 server errors triggered — the alert should arrive in Telegram.')
    })

  return (
    <>
      <PageHeader title="Monitoring" subtitle="Live metrics, alert thresholds and the alerts that were sent.">
        <button className="btn btn-ghost" onClick={testAlert} disabled={busy === 'test'}>
          Send test alert
        </button>
      </PageHeader>

      <ErrorBox error={error} onRetry={load} />
      {!data && !error && <Spinner />}

      {data && (
        <>
          {!data.telegramConfigured && (
            <div className="alert alert-warn">
              Telegram is not configured, so alerts are only logged. Set Telegram:BotToken and Telegram:ChatId.
            </div>
          )}

          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Category</th>
                  <th>Metric</th>
                  <th>Now</th>
                  <th>Alert when</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {data.metrics.map((m) => (
                  <tr key={m.name}>
                    <td>
                      <span className="pill">{CATEGORY_LABELS[m.category]}</span>
                    </td>
                    <td>
                      <div className="strong">{m.name}</div>
                      <div className="muted small">{m.reason}</div>
                    </td>
                    <td className="strong">{m.value}</td>
                    <td>{m.threshold}</td>
                    <td>
                      <span className={`badge ${m.status === 'alert' ? 'badge-danger' : ''}`}>
                        {m.status === 'alert' ? 'ALERT' : 'OK'}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Checks run every {data.checkIntervalSeconds} s
            {data.lastDbCheckUtc && ` · last database check ${formatDate(data.lastDbCheckUtc)}`}.
          </p>

          <div className="split split-even">
            <section className="panel">
              <h2 className="panel-title">Recent alerts</h2>
              {data.alerts.length === 0 ? (
                <p className="muted">No alerts since the API started.</p>
              ) : (
                <ul className="alert-list">
                  {data.alerts.map((a, i) => (
                    <li key={i}>
                      <div className="alert-line">
                        <span className={`badge ${a.level === 'RESOLVED' ? '' : a.level === 'ALERT' ? 'badge-danger' : 'badge-warn'}`}>
                          {a.level}
                        </span>
                        <span className="strong">{a.title}</span>
                      </div>
                      <div className="muted small">
                        {a.metric} = {a.value} (threshold {a.threshold}) · {formatDate(a.atUtc)} ·{' '}
                        {a.delivered ? 'delivered to Telegram' : `not delivered: ${a.deliveryError}`}
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </section>

            {data.demoEnabled && (
              <section className="panel">
                <h2 className="panel-title">Demo triggers</h2>
                <p className="muted small">Use these in the presentation to fire alerts on purpose.</p>
                <div className="demo-list">
                  <div>
                    <div className="strong">AI outage</div>
                    <div className="muted small">
                      Every Gemini call fails. Suggest tags 3 times to see the fallback and the AI alert.
                    </div>
                    <button className="btn btn-ai btn-small" onClick={toggleAiOutage} disabled={busy === 'ai'}>
                      {data.aiOutageSimulated ? 'Turn AI outage OFF' : 'Turn AI outage ON'}
                    </button>
                  </div>
                  <div>
                    <div className="strong">Server errors</div>
                    <div className="muted small">Causes 5 real HTTP 500 errors within a minute.</div>
                    <button className="btn btn-ghost btn-small" onClick={serverErrors} disabled={busy === 'errors'}>
                      Trigger 5 server errors
                    </button>
                  </div>
                  <div>
                    <div className="strong">Database down</div>
                    <div className="muted small">
                      Stop the "SQL Server (SQLEXPRESS)" service; the alert arrives after 3 failed checks (about 45 s).
                    </div>
                  </div>
                  <div>
                    <div className="strong">Low completion at deadline</div>
                    <div className="muted small">
                      Create homework due in 1–2 minutes; when the deadline passes with under 50% done, the alert fires.
                    </div>
                  </div>
                </div>
              </section>
            )}
          </div>
        </>
      )}
    </>
  )
}
