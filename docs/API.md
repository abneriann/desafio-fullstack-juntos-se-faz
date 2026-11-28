# API da Mesa Clara

Use `http://localhost:5181` no desenvolvimento ou `http://localhost:8080` com Docker Compose. Os exemplos usam o Pix de staging da Juntos Se Faz.

| Método e rota | Comportamento |
| --- | --- |
| `GET /health` | Confirma que a API está em execução. |
| `GET /api/products` | Retorna os kits com `id`, `name`, `description` e `priceInCents`. |
| `POST /api/payments` | Valida o pedido, cria um Pix no sandbox e grava o resultado. |
| `GET /api/payments/{id}` | Consulta o pagamento persistido pelo UUID local devolvido na criação. |

## Criar um pagamento

```json
{
  "productId": "agenda-clara",
  "scenario": "approved",
  "requestId": "4bf7949b-3b66-4cdc-aefa-72af66caee10"
}
```

`scenario` aceita `pending`, `approved`, `declined` ou `failed`. O navegador gera um UUID para cada nova tentativa. Se houver uma falha de rede ou a resposta se perder, a repetição da mesma tentativa deve reutilizar aquele UUID. Com um pagamento já gravado, a API devolve o registro existente. Alterar o produto ou o cenário para um UUID já usado gera conflito. O preço sempre vem do catálogo do servidor.

O `201 Created` inclui um cabeçalho `Location` com a URL de consulta. Veja um exemplo do corpo retornado.

```json
{
  "id": "123564c9-a409-45fc-ad5d-70d9fd909113",
  "productId": "agenda-clara",
  "amountInCents": 1900,
  "status": "approved",
  "gatewayPaymentId": "payments_demo",
  "pixCode": "SIMULATED_PIX_NOT_PAYABLE_payments_demo",
  "createdAt": "2026-11-28T12:34:56Z"
}
```

Os identificadores e o horário acima são exemplos. `declined` e `failed` são resultados válidos de uma simulação criada pelo gateway. Falhas na comunicação ou na configuração do gateway são erros HTTP da API.

| HTTP | Significado |
| --- | --- |
| `200` | Consulta encontrada ou repetição de uma criação já registrada. |
| `201` | Pagamento criado e gravado. |
| `400` | Identificador, produto, cenário ou corpo da requisição inválido. |
| `404` | Pagamento não encontrado. |
| `409` | O identificador da tentativa já está vinculado a outra entrada. |
| `429` | Limite temporário de requisições. |
| `502` | O sandbox falhou ou devolveu uma resposta que a API não pôde validar. |
| `503` | Token de staging ausente na configuração da API. |
| `504` | A comunicação com o sandbox excedeu o tempo limite. |

Erros seguem o formato Problem Details. Os erros de validação incluem os campos em `errors`. A API não envia ao navegador o token, detalhes de exceções ou respostas brutas do provedor.
