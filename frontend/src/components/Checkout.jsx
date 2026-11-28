import { useEffect, useRef, useState } from 'react'
import { createPayment, findPayment } from '../lib/api.js'
import { canRefreshPayment, formatMoney, isPaymentId } from '../lib/payments.js'
import PaymentResult from './PaymentResult.jsx'

const pollInterval = 3000
const pollDuration = 18000

function attemptKey(productId) {
  return `mesa-clara-payzu-attempt-v1:${productId}`
}

function readAttempt(productId) {
  try {
    const id = sessionStorage.getItem(attemptKey(productId))
    return isPaymentId(id ?? '') ? id : null
  } catch {
    return null
  }
}

function saveAttempt(productId, id) {
  try {
    if (id) {
      sessionStorage.setItem(attemptKey(productId), id)
    } else {
      sessionStorage.removeItem(attemptKey(productId))
    }
  } catch {
    // The caller also retains the reference for retries on the current page.
  }
}

export default function Checkout({ product, onPaymentCreated, busy, setBusy }) {
  const [error, setError] = useState('')
  const [payment, setPayment] = useState(null)
  const [pollCycle, setPollCycle] = useState(0)
  const [statusError, setStatusError] = useState('')
  const [checkingStatus, setCheckingStatus] = useState(false)
  const attempt = useRef(null)
  const inFlight = useRef(false)
  const result = useRef(null)
  const payButton = useRef(null)
  const refreshButton = useRef(null)
  const focusPayButton = useRef(false)
  const paymentId = payment?.id
  const shouldPoll = canRefreshPayment(payment)

  useEffect(() => {
    if (paymentId) result.current?.focus()

    if (focusPayButton.current) {
      focusPayButton.current = false
      payButton.current?.focus()
    }
  }, [paymentId])

  useEffect(() => {
    if (!shouldPoll) return

    const controller = new AbortController()
    const deadline = Date.now() + pollDuration
    let timer

    async function refreshStatus() {
      const timeLeft = deadline - Date.now()
      if (controller.signal.aborted || timeLeft <= 0) return

      setCheckingStatus(true)
      try {
        const signal = AbortSignal.any([controller.signal, AbortSignal.timeout(timeLeft)])
        const updated = await findPayment(paymentId, signal)
        if (controller.signal.aborted) return

        if (!canRefreshPayment(updated) && document.activeElement === refreshButton.current) result.current?.focus()
        setPayment(current => current?.id === paymentId ? updated : current)
        setStatusError('')
        if (canRefreshPayment(updated) && updated.statusSynced !== false && Date.now() + pollInterval < deadline) {
          timer = setTimeout(refreshStatus, pollInterval)
        }
      } catch {
        if (!controller.signal.aborted) {
          setStatusError('Não foi possível atualizar agora. Você ainda pode consultar pelo ID do pagamento.')
        }
      } finally {
        if (!controller.signal.aborted) setCheckingStatus(false)
      }
    }

    if (pollCycle === 0) {
      timer = setTimeout(refreshStatus, pollInterval)
    } else {
      void refreshStatus()
    }

    return () => {
      clearTimeout(timer)
      controller.abort()
    }
  }, [paymentId, pollCycle, shouldPoll])

  function startNewPayment() {
    focusPayButton.current = true
    setPayment(null)
    setStatusError('')
    setCheckingStatus(false)
    setPollCycle(0)
  }

  function refreshPayment() {
    if (checkingStatus) return

    setStatusError('')
    setPollCycle(current => current + 1)
  }

  async function submit(event) {
    event.preventDefault()

    if (!product || inFlight.current) return

    setError('')
    setBusy(true)
    inFlight.current = true

    try {
      const requestId = attempt.current ?? readAttempt(product.id) ?? crypto.randomUUID()

      attempt.current = requestId
      saveAttempt(product.id, requestId)

      const createdPayment = await createPayment({ productId: product.id, requestId })

      saveAttempt(product.id, null)
      attempt.current = null
      setPayment(createdPayment)
      onPaymentCreated(createdPayment.id)
    } catch (requestError) {
      if ([400, 409, 422].includes(requestError.status)) {
        saveAttempt(product.id, null)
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
        {busy ? 'Criando o pagamento de teste.' : paymentId ? 'Pagamento de teste registrado.' : ''}
      </div>

      {payment ? (
        <>
          <div ref={result} role="region" aria-label="Resultado do pedido" tabIndex={-1}>
            <PaymentResult payment={payment} />
          </div>
          {shouldPoll && (
            <button type="button" className="text-button" ref={refreshButton} aria-disabled={checkingStatus} onClick={refreshPayment}>
              {checkingStatus ? 'Atualizando status…' : 'Atualizar status'}
            </button>
          )}
          {statusError && <p className="message" role="status">{statusError}</p>}
          <button type="button" className="button button--outline checkout__new" onClick={startNewPayment}>
            Novo pagamento
          </button>
        </>
      ) : (
        <form className="checkout__form" onSubmit={submit}>
          <p id="checkout-tip" className="field-tip">A PayZu confirma o Pix de teste automaticamente, em cerca de 10 segundos. Você acompanha tudo nesta página.</p>

          {error && <p className="message message--error" role="alert">{error}</p>}

          <button className="button button--primary checkout__pay" ref={payButton} type="submit" aria-describedby="checkout-tip" disabled={busy || !product}>
            {busy ? 'Gerando Pix…' : error ? 'Tentar novamente' : 'Gerar Pix de teste'}
          </button>
        </form>
      )}

      <p className="checkout__note">O teste não movimenta dinheiro real.</p>
    </section>
  )
}
