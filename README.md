# Mesa Clara

Mesa Clara é uma loja demonstrativa de kits digitais de organização. A pessoa escolhe um kit, inicia um Pix de teste e pode voltar para consultar o mesmo pagamento.

O projeto começou como uma entrega para o desafio técnico da Juntos Se Faz. Esta versão usa o **sandbox do PayZu Pix** como alternativa. O PayZu está fora da lista de provedores do desafio e a aceitação dessa alternativa depende da avaliação. [Enunciado original](https://github.com/juntosefaz/Testevagajunior/blob/main/README.md)

## Tecnologias

- A interface usa **React, JavaScript, CSS e Vite**.
- A API usa **C# e ASP.NET Core 10**, com `HttpClient` para o gateway.
- O banco usa **SQLite** com `Microsoft.Data.Sqlite`. O arquivo é criado na primeira execução.
- A verificação usa **xUnit**, Docker Compose e GitHub Actions.

## Como rodar

### Obter a credencial de teste

Na página de credenciais do PayZu, informe seu e-mail e confirme o código de seis dígitos recebido. O token `sbx_` aparece uma vez e vale 24 horas. É um acesso gratuito ao sandbox, sem CPF e sem cobrança real. Gere um novo token quando o anterior expirar. [Credencial do sandbox PayZu Pix](https://docs.payzu.com.br/sandbox)

### Com Docker

1. Copie [`.env.example`](.env.example) para `.env` e informe o token de teste em `PAYZU_SANDBOX_TOKEN`.
2. Na raiz, execute `docker compose up --build`.
3. Abra [http://localhost:8080](http://localhost:8080).

Interface e API usam a mesma origem. O volume `pagamentos` mantém o banco ao reiniciar o container. Para parar, execute `docker compose down`.

### Para desenvolver

Use o SDK do .NET 10, Node.js 24 e npm. Configure o token localmente antes de iniciar a API.

No Windows, a partir da raiz, execute `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Configurar-Sandbox.ps1`. O comando pede o token com entrada oculta e grava a configuração em `dotnet user-secrets`. Em outros ambientes, defina a variável `PayZu__SandboxToken` no terminal da API ou configure a chave `PayZu:SandboxToken` com o gerenciador de segredos do .NET.

Suba a API em um terminal a partir da raiz com este comando.

```sh
dotnet run --project backend/MesaClara.Api --urls http://localhost:5181
```

Em outro terminal, suba a interface.

```sh
cd frontend
npm ci
npm run dev
```

Abra a URL impressa pelo Vite, normalmente [http://localhost:5173](http://localhost:5173). O Vite encaminha requisições de `/api` para a porta `5181`.

| Configuração | Para que serve |
| --- | --- |
| `PayZu__SandboxToken` | Token `sbx_` lido pelo servidor. A API também aceita `PayZu:SandboxToken` via user secrets em desenvolvimento. |
| `ConnectionStrings__Payments` | Opcional. Altera a conexão SQLite. Por padrão, o banco fica em `backend/MesaClara.Api/.local-data/payments.db`. |
| `PAYZU_SANDBOX_TOKEN` | Entrada do `.env` para Docker Compose. O Compose repassa o valor como `PayZu__SandboxToken`. |

O catálogo e os testes automatizados funcionam sem credenciais. A criação de pagamentos pelo fluxo normal exige a credencial do PayZu. As antigas chaves `Gateway:Token` e `GATEWAY_TOKEN` deixaram de ser usadas.

## Como funciona o pagamento

1. A interface carrega o catálogo da API e envia o ID do kit e o UUID da tentativa.
2. A API valida a entrada, busca o preço no catálogo e chama `POST /v1/pix`. O valor é enviado em reais e o UUID é usado como `clientReference`. [Criação de cobrança no PayZu](https://docs.payzu.com.br/api/post-pix)
3. A API grava o identificador, o valor em centavos, o código Pix simulado e o status no SQLite. A interface usa o identificador local para consultar o pagamento.
4. Para um pagamento pendente do PayZu, a API consulta `GET /v1/pix?id=...` e salva o resultado. Se a consulta falhar, a interface pode mostrar o último status conhecido. [Consulta no PayZu](https://docs.payzu.com.br/api/get-pix)

No fluxo padrão do sandbox, o PayZu cria a cobrança como pendente e simula a confirmação após cerca de dez segundos. A aplicação chama apenas `pix.sandbox.payzu.dev`. Os registros antigos da integração com a Juntos Se Faz continuam no SQLite e são lidos sem chamadas ao provedor anterior. [Comportamento do sandbox](https://docs.payzu.com.br/docs/pix-processamento/sandbox)

Os valores são definidos no servidor. O formulário usa dados fictícios e dispensa dados bancários e informações do comprador. O token fica apenas no servidor, e o projeto ignora o `.env` e os arquivos do banco. A API devolve mensagens de erro próprias e mantém as respostas internas do gateway fora do navegador.

Veja as rotas, os exemplos e os códigos HTTP em [docs/API.md](docs/API.md).

## Organização do código

Abra [`MesaClara.sln`](MesaClara.sln) no editor para navegar pela API em C# e pelos testes.

| Parte | Onde encontrar |
| --- | --- |
| Interface em React e JavaScript | [`App.jsx`](frontend/src/App.jsx) reúne a página. Os [componentes](frontend/src/components) incluem o catálogo, o checkout e a consulta. O [CSS](frontend/src/styles.css) define o layout e os estilos. |
| Comunicação da interface com a API | [`api.js`](frontend/src/lib/api.js) concentra as requisições HTTP. [`payments.js`](frontend/src/lib/payments.js) reúne a formatação e os status exibidos. |
| Entrada da API em C# | [`Program.cs`](backend/MesaClara.Api/Program.cs) configura a aplicação. Os [controllers](backend/MesaClara.Api/Controllers) recebem as requisições, e os [models](backend/MesaClara.Api/Models) definem os dados e contratos. |
| Fluxo do Pix | [`PaymentService.cs`](backend/MesaClara.Api/Services/PaymentService.cs) coordena criação e consulta. [`PayZuGateway.cs`](backend/MesaClara.Api/Services/PayZuGateway.cs) faz as chamadas ao sandbox. |
| Catálogo e banco de dados | [`ProductCatalog.cs`](backend/MesaClara.Api/Data/ProductCatalog.cs) define os kits e preços. [`PaymentRepository.cs`](backend/MesaClara.Api/Data/PaymentRepository.cs) guarda e consulta pagamentos no SQLite. |
| Testes | [`PaymentFlowTests.cs`](tests/MesaClara.Api.Tests/PaymentFlowTests.cs) verifica os fluxos de pagamento. [`PaymentErrorTests.cs`](tests/MesaClara.Api.Tests/PaymentErrorTests.cs) cobre validação e falhas. |
| Ambiente e automação | [`Dockerfile`](Dockerfile), [`compose.yaml`](compose.yaml), [script de configuração](scripts/Configurar-Sandbox.ps1) e [workflow de validação](.github/workflows/validacao.yml). |

Para acompanhar a criação de um Pix, comece no [`Checkout.jsx`](frontend/src/components/Checkout.jsx), siga para o [`PaymentsController.cs`](backend/MesaClara.Api/Controllers/PaymentsController.cs) e depois para o service, o gateway e o repositório. A consulta começa no [`PaymentLookup.jsx`](frontend/src/components/PaymentLookup.jsx) e usa o mesmo controller para ler e, se necessário, atualizar o status salvo.

## Como verificar

Na **validação com o sandbox da PayZu**, o checkout criou um Pix de teste de R$ 19,00 para o kit Agenda Clara. A interface mostrou o pagamento pendente e depois aprovado automaticamente. Ao recarregar a página, a API recuperou o mesmo pagamento aprovado no SQLite. Todas as operações ocorreram no ambiente de testes, sem cobrança real.

```sh
dotnet test tests/MesaClara.Api.Tests
npm --prefix frontend ci
npm --prefix frontend run build
```

Os testes da API usam SQLite e substituem o transporte HTTP para verificar o contrato com o provedor, os dados enviados, a persistência, a validação e as falhas. Eles não precisam de uma credencial real. Use o seguinte roteiro para verificar o fluxo com o sandbox do PayZu.

1. Escolha um kit, gere um Pix de teste e confira o total e o código retornado.
2. Confira o estado **Pendente** e aguarde a confirmação simulada, normalmente em cerca de dez segundos.
3. Abra a consulta pelo ID do pagamento e confira o status salvo. Reinicie a API para verificar que o registro continua no SQLite.
4. Consulte um ID inexistente para conferir a mensagem de erro. Repita em uma tela estreita e navegue pelo formulário usando o teclado.

## Uso de IA

O **Codex (OpenAI)** apoiou o planejamento, a implementação da interface e da API, os testes de integração, a configuração de execução e a documentação. A finalidade foi acelerar a implementação, comparar a leitura do enunciado com o comportamento do sandbox e verificar os casos de erro. **OpenAI ImageGen** gerou a fotografia do destaque da loja a partir de uma descrição de papelaria sobre uma mesa verde oliva.

A validação feita durante o desenvolvimento é reproduzível pelos comandos acima. Para a revisão pessoal do candidato, o roteiro é reproduzir a compra e a consulta no sandbox e acompanhar o caminho pelo controller, service e banco, conferindo de onde vem o preço e por que o status foi persistido.

<details>
<summary>Imagem de destaque e prompt de geração</summary>

O arquivo final está em [`frontend/public/images/mesa-clara-hero.webp`](frontend/public/images/mesa-clara-hero.webp). Foi criado com a ferramenta integrada de geração de imagens do Codex e convertido para WebP.

> Use case: product-mockup. Editorial hero photograph for the original Mesa Clara Brazilian digital stationery storefront. Wide landscape 3:2. Contemporary study desk still life on a solid muted deep olive green matte tabletop. Overlapping realistically printed ivory monthly planner sheets with only subtle grid lines and no readable text, a closed olive linen notebook with rounded edges, and one distinctly mustard yellow notepad. A dark wood graphite pencil at an angle and one discreet silver binder clip. Objects arranged tightly in the center and on the right half, no objects at the far left, shadows visually rich but soft. Fine material detail, elevated design studio studio lighting with gentle sunlight from upper right, near overhead three-quarter composition, cinematic warm highlights. Strong clean contrast of deep olive, off-white paper, and yellow. Make it look like a realistic still life photo rather than a mock web page. No people, no text, no watermark, no grid outside stationery.

</details>
