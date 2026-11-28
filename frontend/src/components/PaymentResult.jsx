import { useState } from 'react'
import { formatMoney, formatPaymentDate, paymentLink, paymentStatuses } from '../lib/payments.js'

const gatewayNames = {
  payzu: 'PayZu',
  'juntos-se-faz': 'Juntos Se Faz (registro anterior)',
}

export default function PaymentResult({ payment, showCopyLink = true }) {
  const [copyMessage, setCopyMessage] = useState('')
  const status = paymentStatuses[payment.status] ?? {
    label: 'Status indisponível',
    description: 'A API retornou um status de pagamento desconhecido.',
  }
  const date = formatPaymentDate(payment.createdAt)
  const gatewayName = gatewayNames[payment.provider]
  const showPixCode = payment.pixCode && (payment.provider !== 'payzu' || payment.status === 'pending')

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
        <span className={`payment-status payment-status--${payment.status}`} role="status" aria-atomic="true">
          {status.label}
        </span>
        <strong>{formatMoney(payment.amountInCents)}</strong>
      </div>
      <p>{status.description}</p>
      {payment.statusSynced === false && (
        <p className="payment-result__warning" role="status">
          {payment.provider === 'juntos-se-faz'
            ? 'Este pagamento foi criado na integração anterior. O status exibido é o que ficou salvo.'
            : 'A consulta ao gateway está indisponível. Mostramos o último status salvo.'}
        </p>
      )}

      <dl className="payment-result__details">
        <div><dt>ID do pagamento</dt><dd>{payment.id}</dd></div>
        {gatewayName && <div><dt>Gateway</dt><dd>{gatewayName}</dd></div>}
        {payment.gatewayPaymentId && <div><dt>Referência do gateway</dt><dd>{payment.gatewayPaymentId}</dd></div>}
        {date && <div><dt>Criado em</dt><dd>{date}</dd></div>}
      </dl>

      {showPixCode && (
        <div className="copy-field">
          <span className="copy-field__label">Código Pix de teste</span>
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
