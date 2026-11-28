const latestPaymentKey = 'mesa-clara-latest-payment'
const paymentLinkParam = 'pagamento'

const currencyFormatter = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
})

const dateFormatter = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
})

export const paymentStatuses = {
  pending: {
    label: 'Pendente',
    description: 'O sandbox criou a transação com status pendente.',
  },
  approved: {
    label: 'Aprovado',
    description: 'O sandbox aprovou este pagamento de teste.',
  },
  declined: {
    label: 'Recusado',
    description: 'O sandbox simulou uma recusa. Você pode testar outro cenário.',
  },
  failed: {
    label: 'Falhou',
    description: 'O sandbox simulou uma falha. Você pode iniciar outro teste.',
  },
}

export function formatMoney(amountInCents) {
  return currencyFormatter.format(amountInCents / 100)
}

export function formatPaymentDate(value) {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? null : dateFormatter.format(date)
}

export function isPaymentId(value) {
  return /^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/i.test(value)
}

export function paymentIdFromUrl() {
  return new URL(location.href).searchParams.get(paymentLinkParam) ?? ''
}

export function getRecentPaymentId() {
  try {
    return localStorage.getItem(latestPaymentKey) ?? ''
  } catch {
    return ''
  }
}

export function rememberPayment(id) {
  try {
    localStorage.setItem(latestPaymentKey, id)
  } catch {
    // The direct URL still works when the browser blocks local storage.
  }

  const url = new URL(location.href)
  url.searchParams.set(paymentLinkParam, id)
  history.replaceState(null, '', url)
}

export function paymentLink(id) {
  const url = new URL(location.href)
  url.searchParams.set(paymentLinkParam, id)
  url.hash = 'consulta'
  return url.href
}
