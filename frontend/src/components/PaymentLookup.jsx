import { useEffect, useRef, useState } from 'react'
import { findPayment } from '../lib/api.js'
import { canRefreshPayment, isPaymentId, paymentIdFromUrl } from '../lib/payments.js'
import PaymentResult from './PaymentResult.jsx'

export default function PaymentLookup({ recentPaymentId }) {
  const [id, setId] = useState(paymentIdFromUrl)
  const [payment, setPayment] = useState(null)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const inFlight = useRef(false)

  async function lookup(value) {
    if (inFlight.current) return

    const trimmed = value.trim()
    if (payment?.id.toLowerCase() !== trimmed.toLowerCase()) setPayment(null)
    setError('')

    if (!isPaymentId(trimmed)) {
      setError('Digite o ID completo do pagamento, exatamente como aparece no pedido.')
      return
    }

    setId(trimmed)
    setLoading(true)
    inFlight.current = true

    try {
      setPayment(await findPayment(trimmed))
    } catch (requestError) {
      setError(requestError.message)
    } finally {
      inFlight.current = false
      setLoading(false)
    }
  }

  useEffect(() => {
    const initialId = paymentIdFromUrl()
    if (initialId) void lookup(initialId)
  }, [])

  function submit(event) {
    event.preventDefault()
    void lookup(id)
  }

  return (
    <section id="consulta" className="lookup" aria-labelledby="lookup-title">
      <div className="lookup__intro">
        <p className="eyebrow">Pagamentos de teste</p>
        <h2 id="lookup-title">Consultar pagamento</h2>
        <p>Use o ID gerado no seu pedido para consultar o status.</p>
      </div>

      <div className="lookup__content">
        <form onSubmit={submit} className="lookup__form">
          <label htmlFor="payment-id">ID do pagamento</label>
          <div className="lookup__fields">
            <input
              id="payment-id"
              name="payment-id"
              value={id}
              onChange={(event) => { setId(event.target.value); setError('') }}
              placeholder="Cole o ID do pedido"
              spellCheck={false}
              autoComplete="off"
              disabled={loading}
              aria-describedby={error ? 'lookup-error' : undefined}
              aria-invalid={Boolean(error) && !isPaymentId(id.trim())}
            />
            <button type="submit" className="button button--primary" disabled={loading}>
              {loading ? 'Consultando…' : 'Consultar'}
            </button>
          </div>

          {recentPaymentId && (
            <button type="button" className="text-button" disabled={loading} onClick={() => lookup(recentPaymentId)}>
              Consultar meu último pagamento
            </button>
          )}
        </form>

        <div role="status" className="sr-only">
          {loading ? 'Consultando o status.' : payment ? 'Pagamento encontrado. O status está disponível abaixo.' : ''}
        </div>
        {error && <p id="lookup-error" className="message message--error" role="alert">{error}</p>}
        {payment && <PaymentResult key={payment.id} payment={payment} />}
        {canRefreshPayment(payment) && (
          <button type="button" className="text-button" aria-disabled={loading} onClick={() => lookup(payment.id)}>
            {loading ? 'Atualizando status…' : 'Atualizar status'}
          </button>
        )}
      </div>
    </section>
  )
}
