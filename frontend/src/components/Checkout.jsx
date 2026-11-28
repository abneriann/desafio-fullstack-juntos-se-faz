import { useEffect, useRef, useState } from 'react'
import { createPayment } from '../lib/api.js'
import { formatMoney, isPaymentId } from '../lib/payments.js'
import PaymentResult from './PaymentResult.jsx'

const scenarios = [
  { value: 'pending', label: 'Pendente' },
  { value: 'approved', label: 'Aprovado' },
  { value: 'declined', label: 'Recusado' },
  { value: 'failed', label: 'Com falha' },
]

function attemptKey(productId, scenario) {
  return `mesa-clara-attempt:${productId}:${scenario}`
}

function readAttempt(productId, scenario) {
  try {
    const id = sessionStorage.getItem(attemptKey(productId, scenario))
    return isPaymentId(id ?? '') ? id : null
  } catch {
    return null
  }
}

function saveAttempt(productId, scenario, id) {
  try {
    if (id) {
      sessionStorage.setItem(attemptKey(productId, scenario), id)
    } else {
      sessionStorage.removeItem(attemptKey(productId, scenario))
    }
  } catch {
    // The caller also retains the reference for retries on the current page.
  }
}

export default function Checkout({ product, onPaymentCreated, busy, setBusy }) {
  const [scenario, setScenario] = useState('pending')
  const [error, setError] = useState('')
  const [payment, setPayment] = useState(null)
  const attempt = useRef(null)
  const inFlight = useRef(false)
  const result = useRef(null)
  const scenarioInput = useRef(null)
  const focusScenario = useRef(false)

  useEffect(() => {
    if (payment) result.current?.focus()

    if (focusScenario.current) {
      focusScenario.current = false
      scenarioInput.current?.focus()
    }
  }, [payment])

  function startNewPayment() {
    focusScenario.current = true
    setPayment(null)
  }

  async function submit(event) {
    event.preventDefault()

    if (!product || inFlight.current) return

    setError('')
    setBusy(true)
    inFlight.current = true

    const key = attemptKey(product.id, scenario)

    try {
      const requestId = attempt.current?.key === key
        ? attempt.current.id
        : readAttempt(product.id, scenario) ?? crypto.randomUUID()

      attempt.current = { key, id: requestId }
      saveAttempt(product.id, scenario, requestId)

      const createdPayment = await createPayment({ productId: product.id, scenario, requestId })

      saveAttempt(product.id, scenario, null)
      attempt.current = null
      setPayment(createdPayment)
      onPaymentCreated(createdPayment.id)
    } catch (requestError) {
      if ([400, 409, 422].includes(requestError.status)) {
        saveAttempt(product.id, scenario, null)
        attempt.current = null
      }
      setError(requestError.message || 'Não foi possível iniciar o pagamento.')
    } finally {
      inFlight.current = false
      setBusy(false)
    }
  }

  return (
    <section id="checkout" className="checkout" aria-labelledby="checkout-title">
      <div className="checkout__heading">
        <div className="checkout__icon" aria-hidden="true"><i /><i /></div>
        <div>
          <p className="eyebrow">Pix de teste</p>
          <h2 id="checkout-title" tabIndex={-1}>Seu pedido</h2>
        </div>
      </div>

      {product ? (
        <div className="checkout__order">
          <div><span>Kit selecionado</span><strong>{product.name}</strong></div>
          <strong>{formatMoney(product.priceInCents)}</strong>
        </div>
      ) : <p className="checkout__empty">Escolha um kit para montar seu pedido.</p>}

      <div role="status" className="sr-only">
        {busy ? 'Criando o pagamento de teste.' : payment ? 'Pagamento de teste registrado.' : ''}
      </div>

      {payment ? (
        <>
          <div ref={result} role="region" aria-label="Resultado do pedido" tabIndex={-1}>
            <PaymentResult payment={payment} />
          </div>
          <button type="button" className="button button--outline checkout__new" onClick={startNewPayment}>
            Novo pagamento
          </button>
        </>
      ) : (
        <form className="checkout__form" onSubmit={submit}>
          <label htmlFor="scenario">Cenário do sandbox</label>
          <select
            id="scenario"
            name="scenario"
            ref={scenarioInput}
            value={scenario}
            onChange={(event) => { setScenario(event.target.value); setError('') }}
            aria-describedby="scenario-tip"
            disabled={busy || !product}
          >
            {scenarios.map(({ value, label }) => <option key={value} value={value}>{label}</option>)}
          </select>
          <p id="scenario-tip" className="field-tip">Escolha qual resposta o gateway de teste deve simular.</p>

          {error && <p className="message message--error" role="alert">{error}</p>}

          <button className="button button--primary checkout__pay" type="submit" disabled={busy || !product}>
            {busy ? 'Gerando Pix…' : error ? 'Tentar novamente' : 'Gerar Pix de teste'}
          </button>
        </form>
      )}

      <p className="checkout__note">O Pix é simulado e não gera cobrança.</p>
    </section>
  )
}
