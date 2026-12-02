import { useState } from 'react'
import QRCode from 'qrcode'
import { api } from '../api'
import { useMe } from '../App'

// Set up or replace the authenticator app. Needs the password again, so a borrowed signed-in browser can't swap in someone else's phone.
export default function Security() {
  const { me, setMe } = useMe()
  const [password, setPassword] = useState(''); const [code, setCode] = useState(''); const [err, setErr] = useState('')
  const [setup, setSetup] = useState<{ key: string; qr: string } | null>(null); const [done, setDone] = useState(false); const [busy, setBusy] = useState(false)
  const on = !!me?.twoFactor; const isAdmin = me?.role === 'SuperAdmin'
  const [notifyErr, setNotifyErr] = useState('')

  const start = async (e: React.FormEvent) => {
    e.preventDefault(); setErr(''); setBusy(true)
    try {
      const r = await api('/api/auth/2fa/setup', { method: 'POST', body: { password } })
      setSetup({ key: r.key, qr: await QRCode.toDataURL(r.uri, { margin: 1, width: 220 }) }); setPassword(''); setCode(''); setDone(false)
    } catch (x: any) { setErr(x.message) } finally { setBusy(false) }
  }

  const confirm = async (e: React.FormEvent) => {
    e.preventDefault(); setErr('')
    try { setMe(await api('/api/auth/2fa/confirm', { method: 'POST', body: { code } })); setSetup(null); setDone(true) }
    catch (x: any) { setErr(x.message) }
  }

  return (
    <>
      <h1>Security</h1>
      <div className="card">
        <h2>Authenticator app</h2>
        <p>{on ? 'On. When you sign in, enter the 6-digit code from your authenticator app.' : 'Not set up yet. Until you set it up, sign-in uses a code emailed to you.'}</p>
        {done && <div className="banner ok">Your authenticator app is set up. Use it the next time you sign in.</div>}

        {!setup && (
          <form onSubmit={start}>
            <label>Confirm your password<input type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} required /></label>
            {on && <p className="muted">Replacing it switches your current app off straight away. If you stop part-way, sign in with an emailed code and set it up again.</p>}
            {err && <p className="error">{err}</p>}
            <button className="primary" type="submit" disabled={busy}>{on ? 'Replace authenticator app' : 'Set up authenticator app'}</button>
          </form>
        )}

        {setup && (
          <form onSubmit={confirm}>
            <ol>
              <li>Install an authenticator app on your phone (Microsoft Authenticator, Google Authenticator or similar).</li>
              <li>Scan this code in the app, or type the key in by hand.</li>
            </ol>
            <img src={setup.qr} alt="QR code for your authenticator app" width={220} height={220} />
            <p>Key: <code>{setup.key}</code></p>
            <label>Then enter the 6-digit code the app shows<input inputMode="numeric" autoComplete="one-time-code" pattern="[0-9 ]*" maxLength={10} value={code} onChange={e => setCode(e.target.value)} autoFocus required /></label>
            {err && <p className="error">{err}</p>}
            <button className="primary" type="submit">Turn on</button>
          </form>
        )}
      </div>

      {isAdmin && (
        <div className="card">
          <h2>Notifications</h2>
          <label className="check"><input type="checkbox" checked={me?.notify !== false} onChange={async e => {
            setNotifyErr(''); try { const r = await api('/api/auth/notify', { method: 'POST', body: { notify: e.target.checked } }); if (me) setMe({ ...me, notify: r.notify }) } catch (x: any) { setNotifyErr(x.message) }
          }} /> Email me when someone needs attention (for example a password reset request)</label>
          {notifyErr && <p className="error">{notifyErr}</p>}
        </div>
      )}

      <div className="card">
        <h2>Sessions</h2>
        <p>Signed in on a computer you don't trust, or lost a device that was remembered? This signs you out everywhere and makes every browser ask for a code again.</p>
        <button onClick={async () => { await api('/api/auth/sign-out-everywhere', { method: 'POST' }); setMe(null); location.href = '/login' }}>Sign out everywhere</button>
      </div>
    </>
  )
}
