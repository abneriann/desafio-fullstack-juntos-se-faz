# Mesa Clara

Mesa Clara é uma loja demonstrativa de kits digitais de organização. A pessoa escolhe um kit, inicia um Pix de teste e pode voltar para consultar o mesmo pagamento. O projeto foi desenvolvido para o [desafio técnico da Juntos Se Faz](https://github.com/juntosefaz/Testevagajunior/blob/main/README.md).

## Tecnologias

- A interface usa **React, JavaScript, CSS e Vite**.
- A API usa **C# e ASP.NET Core 10**, com `HttpClient` para o gateway.
- O banco usa **SQLite** com `Microsoft.Data.Sqlite`. O arquivo é criado na primeira execução.
- A verificação usa **xUnit**, Docker Compose e GitHub Actions.

## Como rodar

### Com Docker

1. Copie [`.env.example`](.env.example) para `.env` e informe o token de staging em `GATEWAY_TOKEN`.
2. Na raiz, execute `docker compose up --build`.
3. Abra [http://localhost:8080](http://localhost:8080).

Interface e API usam a mesma origem. O volume `pagamentos` mantém o banco ao reiniciar o container. Para parar, execute `docker compose down`.

### Para desenvolver

Use o SDK do .NET 10, Node.js 24 e npm. Configure o token localmente antes de iniciar a API.

No Windows, a partir da raiz, execute `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Configurar-Sandbox.ps1`. O comando pede o token com entrada oculta e grava a configuração em `dotnet user-secrets`. Em outros ambientes, defina a variável `Gateway__Token` no terminal da API ou use o gerenciador de segredos do .NET para preencher a chave `Gateway:Token`.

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
| `Gateway__Token` | Token de staging lido pelo servidor. A API também aceita `Gateway:Token` via user secrets em desenvolvimento. |
| `ConnectionStrings__Payments` | Opcional. Altera a conexão SQLite. Por padrão, o banco fica em `backend/MesaClara.Api/.local-data/payments.db`. |
| `GATEWAY_TOKEN` | Entrada do `.env` para Docker Compose. O Compose repassa o valor como `Gateway__Token`. |

O catálogo e os testes automatizados funcionam sem credenciais. A criação de pagamentos pelo fluxo normal exige o token. O cadastro e a ativação são feitos no [portal de desenvolvimento da Juntos Se Faz](https://www.juntosefaz.com.br/gateway/conta?tab=cadastro).

## Como funciona o pagamento

1. A interface carrega o catálogo da API e envia o ID do kit, o cenário de teste e uma identificação da tentativa.
2. A API valida a entrada, busca o preço no próprio catálogo e envia a criação ao endpoint `/payments` do [sandbox oficial](https://www.juntosefaz.com.br/gateway/docs#payments).
3. A API grava o identificador, o valor em centavos, o código Pix simulado e o status devolvido no SQLite. A interface usa o ID local para consultar o pagamento depois.

O sandbox simula os estados pendente, aprovado, recusado e falhou. Cada transação preserva o status retornado na criação. O endpoint de consulta do provedor devolve dados demonstrativos, sem guardar pagamentos anteriores. Por isso, o GET da aplicação consulta a própria base. O código Pix gerado em staging não pode ser pago.

Os valores são definidos no servidor. O formulário usa dados fictícios e dispensa dados bancários e informações do comprador. O token fica apenas no servidor, e o projeto ignora o `.env` e os arquivos do banco. A API devolve mensagens de erro próprias e mantém as respostas internas do gateway fora do navegador.

Veja as rotas, os exemplos e os códigos HTTP em [docs/API.md](docs/API.md).

## Organização do código

`MesaClara.sln` reúne a API e os testes para abrir no editor.

```text
frontend/src/                  Interface, componentes, requisições e estilos
backend/MesaClara.Api/         API em C#
  Controllers/                 Rotas HTTP e respostas
  Models/                      Contratos e dados do catálogo e do pagamento
  Services/                    Fluxo de pagamento e comunicação com o gateway
  Data/                        Persistência e consultas no SQLite
tests/MesaClara.Api.Tests/      Testes da API com SQLite e transporte HTTP de teste
```

Para seguir uma compra no código, comece pela rota de criação no controller, que valida a entrada. O service coordena a chamada ao gateway e a gravação. A consulta posterior começa no mesmo controller e retorna os dados gravados no SQLite.

## Como verificar

```sh
dotnet test tests/MesaClara.Api.Tests
npm --prefix frontend ci
npm --prefix frontend run build
```

Os testes da API usam SQLite e substituem o transporte HTTP para verificar o contrato com o provedor, os dados enviados, a persistência, a validação e as falhas. Eles não usam token. Use o seguinte roteiro para verificar o fluxo com o sandbox oficial.

1. Escolha um kit, gere um Pix em cenário **Aprovado** e confira o status e o total.
2. Recarregue a página do pagamento e consulte o mesmo registro.
3. Crie outra transação em **Recusado** e confira a mensagem exibida.
4. Repita em uma tela estreita e navegue pelo formulário usando o teclado.

## Uso de IA

O **Codex (OpenAI)** apoiou o planejamento, a implementação da interface e da API, os testes de integração, a configuração de execução e a documentação. A finalidade foi acelerar a implementação, comparar a leitura do enunciado com o comportamento do sandbox e verificar os casos de erro. **OpenAI ImageGen** gerou a fotografia do destaque da loja a partir de uma descrição de papelaria sobre uma mesa verde oliva.

A validação feita durante o desenvolvimento é reproduzível pelos comandos acima. Para a revisão pessoal do candidato, o roteiro é reproduzir a compra e a consulta no sandbox e acompanhar o caminho pelo controller, service e banco, conferindo de onde vem o preço e por que o status foi persistido.

<details>
<summary>Imagem de destaque e prompt de geração</summary>

O arquivo final está em [`frontend/public/images/mesa-clara-hero.webp`](frontend/public/images/mesa-clara-hero.webp). Foi criado com a ferramenta integrada de geração de imagens do Codex e convertido para WebP.

> Use case: product-mockup. Editorial hero photograph for the original Mesa Clara Brazilian digital stationery storefront. Wide landscape 3:2. Contemporary study desk still life on a solid muted deep olive green matte tabletop. Overlapping realistically printed ivory monthly planner sheets with only subtle grid lines and no readable text, a closed olive linen notebook with rounded edges, and one distinctly mustard yellow notepad. A dark wood graphite pencil at an angle and one discreet silver binder clip. Objects arranged tightly in the center and on the right half, no objects at the far left, shadows visually rich but soft. Fine material detail, elevated design studio studio lighting with gentle sunlight from upper right, near overhead three-quarter composition, cinematic warm highlights. Strong clean contrast of deep olive, off-white paper, and yellow. Make it look like a realistic still life photo rather than a mock web page. No people, no text, no watermark, no grid outside stationery.

</details>
