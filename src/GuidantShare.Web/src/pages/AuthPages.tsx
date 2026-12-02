import { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { api } from '../api'
import { useMe } from '../App'

function Card({ title, children }: { title: string; children: React.ReactNode }) {
  return <div className="center"><div className="card auth"><img src="/guidant-logo.png" alt="Guidant MSO" className="auth-logo" /><div className="brand-title">GuidantShare</div><h1>{title}</h1>{children}</div></div>
}

type Method = 'authenticator' | 'email'
type CodeStep = { token: string; method: Method; methods: Method[]; email: string }

export function Login() {
  const { setMe } = useMe(); const nav = useNavigate()
  const [email, setEmail] = useState(''); const [password, setPassword] = useState(''); const [err, setErr] = useState('')
  const [step, setStep] = useState<CodeStep | null>(null); const [code, setCode] = useState(''); const [remember, setRemember] = useState(true); const [other, setOther] = useState(false); const [note, setNote] = useState('')
  // Signed in: people who haven't set up the authenticator app yet are taken straight to Settings, where they must do it before anything else
  const finish = (me: any) => { setMe(me); nav(me.twoFactorRequired && !me.twoFactor ? '/settings' : '/') }

  const emailedNote = (sent: boolean, to: string) => sent ? `We emailed a 6-digit code to ${to}. It can take a minute to arrive.` : `A code was emailed to ${to} a moment ago. Check your inbox.`

  const submitPassword = async (e: React.FormEvent) => {
    e.preventDefault(); setErr('')
    try {
      const r = await api('/api/auth/login', { method: 'POST', body: { email, password } })
      if (r.step === 'code') { setStep({ token: r.pendingToken, method: r.method, methods: r.methods, email: r.email }); setCode(''); setOther(false); setNote(r.method === 'email' ? emailedNote(true, r.email) : ''); setPassword('') }
      else finish(r)
    } catch (x: any) { setErr(x.message) }
  }

  const submitCode = async (e: React.FormEvent) => {
    e.preventDefault(); if (!step) return; setErr('')
    try { finish(await api('/api/auth/2fa/verify', { method: 'POST', body: { pendingToken: step.token, method: step.method, code, remember } })) }
    catch (x: any) { setErr(x.message); setCode(''); if (x.code === 'expired') setStep(null) }
  }

  const choose = async (m: Method) => {
    if (!step) return
    setErr(''); setCode(''); setOther(false)
    if (m === 'email') {
      try { const r = await api('/api/auth/2fa/email-code', { method: 'POST', body: { pendingToken: step.token } }); setNote(emailedNote(r.sent, step.email)) }
      catch (x: any) { setErr(x.message); if (x.code === 'expired') setStep(null); return }
    } else setNote('')
    setStep({ ...step, method: m })
  }

  if (step) return (
    <Card title="Enter your code">
      <form onSubmit={submitCode}>
        <p>{step.method === 'authenticator' ? 'Open your authenticator app and enter the 6-digit code shown for GuidantShare.' : note}</p>
        <label>6-digit code<input inputMode="numeric" autoComplete="one-time-code" pattern="[0-9 ]*" maxLength={10} value={code} onChange={e => setCode(e.target.value)} autoFocus required /></label>
        <label className="check"><input type="checkbox" checked={remember} onChange={e => setRemember(e.target.checked)} /> Remember me on this device for 14 days (don't ask for a code again)</label>
        {err && <p className="error">{err}</p>}
        <button className="primary" type="submit">Sign in</button>
        {step.methods.length > 1 && !other && <p><button type="button" className="link" onClick={() => setOther(true)}>Try another way</button></p>}
        {other && (
          <div className="stack">
            <p>Choose how to get your code:</p>
            {step.methods.map(m => (
              <button type="button" key={m} onClick={() => choose(m)} disabled={m === step.method}>
                {m === 'authenticator' ? 'Authenticator app' : 'Email me a code'}{m === step.method ? ' (current)' : ''}
              </button>
            ))}
          </div>
        )}
        <p><button type="button" className="link" onClick={() => { setStep(null); setErr('') }}>Back to sign in</button></p>
      </form>
    </Card>
  )

  return (
    <Card title="Sign in">
      <form onSubmit={submitPassword}>
        <label>Email<input type="email" value={email} onChange={e => setEmail(e.target.value)} autoFocus required /></label>
        <label>Password<input type="password" value={password} onChange={e => setPassword(e.target.value)} required /></label>
        {err && <p className="error">{err}</p>}
        <button className="primary" type="submit">Continue</button>
        <p><Link to="/forgot-password">Forgot password?</Link></p>
      </form>
    </Card>
  )
}

export function AcceptInvite() {
  const [sp] = useSearchParams(); const token = sp.get('token') ?? ''; const nav = useNavigate()
  const [email, setEmail] = useState(''); const [pw, setPw] = useState(''); const [err, setErr] = useState(''); const [bad, setBad] = useState(false)
  useEffect(() => { api(`/api/auth/invite-info?token=${encodeURIComponent(token)}`).then(r => setEmail(r.email)).catch(x => { setBad(true); setErr(x.message) }) }, [token])
  if (bad) return <Card title="Invite"><p className="error">{err}</p><Link to="/login">Go to sign in</Link></Card>
  return (
    <Card title="Set your password">
      <form onSubmit={async e => { e.preventDefault(); setErr(''); try { await api('/api/auth/accept-invite', { method: 'POST', body: { token, password: pw } }); nav('/login') } catch (x: any) { setErr(x.message) } }}>
        <label>Email<input value={email} readOnly /></label>
        <label>New password (min 12 characters)<input type="password" value={pw} minLength={12} onChange={e => setPw(e.target.value)} required /></label>
        {err && <p className="error">{err}</p>}
        <button className="primary" type="submit">Create account</button>
      </form>
    </Card>
  )
}

export function Forgot() {
  const [email, setEmail] = useState(''); const [done, setDone] = useState(false)
  return (
    <Card title="Reset password">
      {done ? <p>If that email has an account, an administrator has been asked to reset your password. They will send you a reset link by email. This can take a little while: you do not need to ask again.</p> :
        <form onSubmit={async e => { e.preventDefault(); await api('/api/auth/forgot-password', { method: 'POST', body: { email } }); setDone(true) }}>
          <label>Email<input type="email" value={email} onChange={e => setEmail(e.target.value)} required /></label>
          <button className="primary" type="submit">Ask an administrator to reset it</button>
        </form>}
      <p><Link to="/login">Back to sign in</Link></p>
    </Card>
  )
}

export function Reset() {
  const [sp] = useSearchParams(); const nav = useNavigate()
  const [pw, setPw] = useState(''); const [err, setErr] = useState('')
  return (
    <Card title="Choose a new password">
      <form onSubmit={async e => { e.preventDefault(); setErr(''); try { await api('/api/auth/reset-password', { method: 'POST', body: { email: sp.get('email'), token: sp.get('token'), password: pw } }); nav('/login') } catch (x: any) { setErr(x.message) } }}>
        <label>New password (min 12 characters)<input type="password" minLength={12} value={pw} onChange={e => setPw(e.target.value)} required /></label>
        {err && <p className="error">{err}</p>}
        <button className="primary" type="submit">Save password</button>
      </form>
    </Card>
  )
}
