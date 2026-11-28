# API da Mesa Clara

Use `http://localhost:5181` no desenvolvimento ou `http://localhost:8080` com Docker Compose. Os exemplos usam o sandbox do PayZu Pix.

| Método e rota | Comportamento |
| --- | --- |
| `GET /health` | Confirma que a API está em execução. |
| `GET /api/products` | Retorna os kits com `id`, `name`, `description` e `priceInCents`. |
| `POST /api/payments` | Valida o pedido, cria um Pix no sandbox e grava o resultado. |
| `GET /api/payments/{id}` | Consulta o UUID local devolvido na criação e atualiza pagamentos do PayZu ainda pendentes. |

## Criar um pagamento

```json
{
  "productId": "agenda-clara",
  "requestId": "4bf7949b-3b66-4cdc-aefa-72af66caee10"
}
```

O navegador gera um UUID para cada nova tentativa. Se houver uma falha de rede ou a resposta se perder, a repetição da mesma tentativa deve reutilizar aquele UUID. Com um pagamento já gravado, a API devolve o registro existente. Usar o mesmo UUID com outro produto gera conflito. O preço sempre vem do catálogo do servidor.

O `201 Created` inclui um cabeçalho `Location` com a URL de consulta. Veja um exemplo do corpo retornado.

```json
{
  "id": "123564c9-a409-45fc-ad5d-70d9fd909113",
  "productId": "agenda-clara",
  "amountInCents": 1900,
  "status": "pending",
  "gatewayPaymentId": "payzu_sandbox_exemplo",
  "pixCode": "000201...EXEMPLO_DE_SANDBOX",
  "createdAt": "2026-11-28T12:34:56Z",
  "provider": "payzu",
  "statusSynced": true
}
```

O código Pix e os identificadores acima são ilustrativos. O fluxo padrão começa em `pending` e a confirmação simulada do PayZu é retornada como `approved`. Os estados `declined` e `failed` também representam resultados do provedor. Se uma consulta de pagamento pendente falhar, a API devolve `200` com o último status salvo e `statusSynced: false`. Registros antigos têm `provider: "juntos-se-faz"` e são consultados apenas no banco local.

Por dentro, a criação usa `POST /v1/pix` com valor decimal em reais e `clientReference` derivado do `requestId`. A atualização usa `GET /v1/pix?id=...` com o ID atribuído pelo PayZu. O servidor mantém a credencial de teste e envia o cabeçalho de autenticação ao host de sandbox. [Criação no PayZu](https://docs.payzu.com.br/api/post-pix) · [Consulta no PayZu](https://docs.payzu.com.br/api/get-pix)

| HTTP | Significado |
| --- | --- |
| `200` | Consulta encontrada ou repetição de uma criação já registrada. |
| `201` | Pagamento criado e gravado. |
| `400` | Identificador, produto ou corpo da requisição inválido. |
| `404` | Pagamento não encontrado. |
| `409` | O identificador da tentativa já está vinculado a outra entrada. |
| `429` | Limite temporário de requisições. |
| `502` | O sandbox falhou ou devolveu uma resposta que a API não pôde validar. |
| `503` | Credencial de sandbox ausente ou com prefixo inválido na configuração da API. |
| `504` | A comunicação com o sandbox excedeu o tempo limite. |

Erros seguem o formato Problem Details. Os erros de validação incluem os campos em `errors`. A API não envia ao navegador o token, detalhes de exceções ou respostas brutas do provedor.
