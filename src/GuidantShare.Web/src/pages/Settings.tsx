import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { api, fmtDate } from '../api'
import { useMe } from '../App'
import Security from './Security'

// Settings for everyone: the Security section. Administrators also get the ShareFile connection.
export default function Settings() {
  const { me } = useMe()
  const isAdmin = me?.role === 'SuperAdmin'
  const forced = !!me?.twoFactorRequired && !me.twoFactor      // setting up the authenticator app comes first
  return (
    <>
      <h1>Settings</h1>
      {forced && <Security />}
      {isAdmin && <ShareFileSettings />}
      {!forced && <Security />}
    </>
  )
}

function ShareFileSettings() {
  const [sp] = useSearchParams()
  const [st, setSt] = useState<any>(null); const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null)
  const [f, setF] = useState({ clientId: '', clientSecret: '' })
  const load = () => api('/api/sharefile/status').then(s => { window.dispatchEvent(new Event('sf-status-changed')); setSt(s); setF(x => ({ ...x, clientId: s.clientId ?? '' })) })
  useEffect(() => { load() }, [])
  useEffect(() => {
    const r = sp.get('result'); if (r) setMsg(r === 'connected' ? { ok: true, text: 'ShareFile connected for GuidantShare.' } : { ok: false, text: 'ShareFile connection failed. Try again.' })
  }, [sp])
  const run = async (fn: () => Promise<any>) => { setMsg(null); try { await fn() } catch (x: any) { setMsg({ ok: false, text: x.message }) } load() }
  if (!st) return <p className="muted">Loading…</p>

  // Opens ShareFile's approval page in a new tab. The tab is opened first, straight from the click, so pop-up blockers allow it.
  const connect = (saveFirst: boolean) => run(async () => {
    const w = window.open('about:blank', '_blank')
    try {
      if (saveFirst) { await api('/api/sharefile/settings', { method: 'POST', body: f }); setF(x => ({ ...x, clientSecret: '' })) }
      const r = await api('/api/sharefile/connect', { method: 'POST' })
      if (w) w.location.href = r.url; else window.open(r.url, '_blank')
    } catch (x) { w?.close(); throw x }
  })

  return (
    <>
      <h2>ShareFile connection</h2>
      <div className="card">
        <div className="sf-head">
          <span className={`pill ${st.connected ? '' : 'warn'}`}>{st.connected ? 'Connected' : 'Not connected'}</span>
          <span className="muted">
            {st.connected ? <>Owner account on <b>{st.subdomain}.sharefile.com</b> · connected by {st.connectedBy} on {fmtDate(st.connectedUtc)}</>
              : st.configured ? 'Settings are saved. Click Connect to sign in with the owner account.'
              : 'Fill in the ShareFile app settings, then click Save and connect.'}
          </span>
        </div>
        {st.error && <p className="error">{st.error}</p>}
        {msg && <div className={`banner ${msg.ok ? 'ok' : 'warn'}`} style={{ marginTop: 12 }}>{msg.text}</div>}

        <form onSubmit={e => { e.preventDefault(); connect(true) }}>
          <div className="sf-grid">
            <label>Client ID<input name="sf-client-id" autoComplete="off" value={f.clientId} onChange={e => setF({ ...f, clientId: e.target.value })} required /></label>
            <label>Client secret {st.configured && <span className="muted">(saved, leave blank to keep)</span>}<input type="password" name="sf-client-secret" autoComplete="new-password" value={f.clientSecret} onChange={e => setF({ ...f, clientSecret: e.target.value })} /></label>
          </div>
          <p className="muted sf-hint">The ShareFile app must have this exact redirect URI registered: <code>{st.redirectUri}</code></p>

          <div className="sf-actions">
            <button className="primary" type="submit" title="Saves these settings (encrypted), then opens ShareFile so you can approve">Save and connect</button>
            {st.configured && <button type="button" onClick={() => connect(false)} title="Signs in to ShareFile again with the saved settings. The fields above are not saved or changed.">{st.connected ? 'Reconnect' : 'Connect'}</button>}
            <span className="sf-spacer" />
            {st.connected && <button type="button" onClick={() => run(() => api('/api/sharefile/disconnect', { method: 'POST' }))}>Disconnect</button>}
          </div>
        </form>

      </div>
    </>
  )
}
