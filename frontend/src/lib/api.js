class ApiError extends Error {
  constructor(message, status) {
    super(message)
    this.status = status
  }
}

async function requestJson(path, options) {
  let response

  try {
    response = await fetch(path, {
      ...options,
      signal: AbortSignal.timeout(15000),
    })
  } catch {
    throw new ApiError('A API não respondeu. Verifique a conexão e tente novamente.')
  }

  const body = await response.json().catch(() => null)

  if (response.ok && body !== null) {
    return body
  }

  const validationMessage = Object.values(body?.errors ?? {}).flat()[0]
  const message = validationMessage || body?.detail || body?.title
  const fallbackMessage = response.status === 404
    ? 'Pagamento não encontrado. Confira o identificador e tente novamente.'
    : 'Não foi possível concluir a operação. Tente novamente em instantes.'

  throw new ApiError(message || fallbackMessage, response.status)
}

export function listProducts() {
  return requestJson('/api/products')
}

export function createPayment(order) {
  return requestJson('/api/payments', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(order),
  })
}

export function findPayment(id) {
  return requestJson(`/api/payments/${encodeURIComponent(id)}`)
}
