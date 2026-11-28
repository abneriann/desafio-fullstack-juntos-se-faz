import { useState } from 'react'
import { formatMoney, formatPaymentDate, paymentLink, paymentStatuses } from '../lib/payments.js'

export default function PaymentResult({ payment, showCopyLink = true }) {
  const [copyMessage, setCopyMessage] = useState('')
  const status = paymentStatuses[payment.status] ?? {
    label: 'Status indisponível',
    description: 'A API retornou um status de pagamento desconhecido.',
  }
  const date = formatPaymentDate(payment.createdAt)

  async function copy(value, label) {
    try {
      await navigator.clipboard.writeText(value)
      setCopyMessage(`${label} copiado.`)
    } catch {
      setCopyMessage('A cópia não está disponível. Selecione o texto para copiar.')
    }
  }

  return (
    <div className="payment-result">
      <div className="payment-result__top">
        <span className={`payment-status payment-status--${payment.status}`}>
          {status.label}
        </span>
        <strong>{formatMoney(payment.amountInCents)}</strong>
      </div>
      <p>{status.description}</p>

      <dl className="payment-result__details">
        <div><dt>ID do pagamento</dt><dd>{payment.id}</dd></div>
        {payment.gatewayPaymentId && <div><dt>Referência do gateway</dt><dd>{payment.gatewayPaymentId}</dd></div>}
        {date && <div><dt>Criado em</dt><dd>{date}</dd></div>}
      </dl>

      {payment.pixCode && (
        <div className="copy-field">
          <span className="copy-field__label">Código Pix simulado</span>
          <code>{payment.pixCode}</code>
          <button type="button" className="text-button" onClick={() => copy(payment.pixCode, 'Código')}>
            Copiar código
          </button>
        </div>
      )}

      {showCopyLink && (
        <button type="button" className="text-button" onClick={() => copy(paymentLink(payment.id), 'Link')}>
          Copiar link de consulta
        </button>
      )}
      <div className="copy-message" role="status">{copyMessage}</div>
    </div>
  )
}
