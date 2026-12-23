<div align="center">

# 💰 Carteira Digital

**Contas, depósitos, saques e transferências em C# / .NET 10 + PostgreSQL.**<br/>
O produto é pequeno de propósito: **os protagonistas são os testes.**

[![CI](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/ci.yml/badge.svg)](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/ci.yml)
[![Mutação](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/mutation-nightly.yml/badge.svg)](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/mutation-nightly.yml)
[![CodeQL](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/codeql.yml/badge.svg)](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/codeql.yml)
[![Carga](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/load.yml/badge.svg)](https://github.com/MatheusBack/CarteiraDigital/actions/workflows/load.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL 18](https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-chiseled-2496ED?logo=docker&logoColor=white)
![Testes](https://img.shields.io/badge/testes-179-2ea44f)
![Cobertura](https://img.shields.io/badge/cobertura-95%25-2ea44f)
![Mutation score](https://img.shields.io/badge/mutation%20score-90%25-2ea44f)

[Como rodar](#-como-rodar) · [A API](#-a-api) · [Testes](#-testes) · [Como funciona](#-como-funciona) · [CI/CD](#-cicd) · [Decisões](#-decisões-técnicas) · [PROJETO.md](PROJETO.md)

</div>

---

## 🎯 Por que este projeto existe

Em sistema financeiro, um bug não é "só um bug": é **cobrar duas vezes**, deixar **saldo negativo** ou **perder dinheiro no caminho**. Este projeto mostra como *provar* que isso não acontece:

<table>
<tr>
<td width="33%" valign="top">

### 🧪 Testes que pegam bugs
**179 testes** em 4 camadas, mais carga com k6. O Stryker.NET altera o código de propósito, e **90,5% dessas alterações** são detectadas.

</td>
<td width="33%" valign="top">

### 🛡️ Banco que se defende
Se um bug passar pelo código, o PostgreSQL recusa: `CHECK` de saldo, ledger imutável por trigger e travas ordenadas sem deadlock.

</td>
<td width="33%" valign="top">

### 🚦 Pipeline que barra
Avisos viram erro, pacote vulnerável quebra o build, cobertura < 90% e mutação < 80% reprovam. A release sai assinada, com SBOM.

</td>
</tr>
</table>

### Em números

| 🧪 Testes | 📈 Cobertura de linhas | 🧬 Mutation score | ⚡ Concorrência testada | 🔁 Workflows de CI/CD |
|:---:|:---:|:---:|:---:|:---:|
| **179** | **95,6%** | **90,5%** | **200** transferências simultâneas | **8** |

---

## 🚀 Como rodar

> **Pré-requisitos:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) e [Docker](https://www.docker.com/products/docker-desktop/).

```bash
git clone https://github.com/MatheusBack/CarteiraDigital.git
cd CarteiraDigital

dotnet test                                   # todos os testes (sobe um Postgres em container sozinho)
docker compose --profile app up --build       # API + Postgres + antifraude → http://localhost:5080/scalar
```

Abra **http://localhost:5080/scalar** para testar todos os endpoints no navegador.

<details>
<summary><b>🐘 Sem Docker? Use um Postgres local para os testes</b></summary>

<br/>

Aponte `WALLET_TEST_POSTGRES` para um servidor Postgres. Cada execução cria um banco temporário e o apaga no fim:

```bash
# bash
export WALLET_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=postgres"
# PowerShell
$env:WALLET_TEST_POSTGRES = "Host=localhost;Port=5432;Username=postgres;Password=postgres"

dotnet test
```

</details>

<details>
<summary><b>🛠️ Rodar a API pelo SDK (para depurar)</b></summary>

<br/>

```bash
docker compose up -d                  # só Postgres + antifraude simulado
dotnet run --project src/Wallet.Api   # cria as tabelas na primeira execução → http://localhost:5080/scalar
```

</details>

<details>
<summary><b>📋 Outros comandos úteis</b></summary>

<br/>

```bash
# por camada
dotnet test --project tests/Wallet.Domain.Tests         # unitários + propriedade (sem banco, ~4 s)
dotnet test --project tests/Wallet.Architecture.Tests   # regras de arquitetura
dotnet test --project tests/Wallet.Contract.Tests       # contrato com o antifraude
dotnet test --project tests/Wallet.Integration.Tests    # API + Postgres real

# um grupo de testes só
dotnet test --project tests/Wallet.Integration.Tests -- --filter-class "Wallet.Integration.Tests.IdempotencyTests"

# mesmas regras do CI
dotnet build -c Release               # avisos viram erros
dotnet format --verify-no-changes     # formatação

# testes de mutação (Stryker.NET)
dotnet tool install --global dotnet-stryker --version 5.2.0
cd src/Wallet.Domain
dotnet stryker --test-runner mtp --test-project ../../tests/Wallet.Domain.Tests/Wallet.Domain.Tests.csproj --break-at 80

# teste de carga (com a API em container)
docker run --rm --network host -v "$PWD/tests/load:/scripts:ro" -e API=http://localhost:5080 grafana/k6 run /scripts/transfer.js

# nova migration
dotnet tool restore
dotnet ef migrations add NomeDaMudanca -p src/Wallet.Infrastructure -s src/Wallet.Infrastructure -o Persistence/Migrations
```

</details>

---

## 🌐 A API

| Método | Rota | O que faz | Quem pode |
|---|---|---|---|
| `POST` | `/accounts` | Abre conta (nome, CPF e senha) | Qualquer um |
| `POST` | `/auth/login` | Troca CPF + senha por um token Bearer (JWT, 15 min) | Qualquer um |
| `POST` | `/auth/admin/token` | Token de administrador (header `X-Admin-Key`) | Quem tem a chave |
| `GET` | `/accounts/{id}` | Saldo e dados (CPF mascarado: `***.982.247-**`) | Dono ou admin |
| `GET` | `/accounts/{id}/statement?limit=50&cursor=` | Extrato paginado, do mais recente ao mais antigo | Dono ou admin |
| `POST` | `/accounts/{id}/deposits` | Depósito 🔑 | Só o dono |
| `POST` | `/accounts/{id}/withdrawals` | Saque 🔑 | Só o dono |
| `POST` | `/transfers` | Transferência 🔑 | Só o dono da origem |
| `GET` | `/transfers/{id}` | Consulta uma transferência | Origem, destino ou admin |
| `POST` | `/admin/accounts/{id}/block` · `/unblock` | Bloqueia / desbloqueia | Só admin |
| `GET` | `/health/live` · `/health/ready` | Health checks (o `ready` testa o banco) | Qualquer um |

🔑 exige o header **`Idempotency-Key`**. Valores sempre em **reais, com até 2 casas decimais** (`150.75`).

> Nem o administrador movimenta dinheiro de ninguém: ele só consulta e bloqueia. Quem não participa de uma transferência recebe `404`, e não `403`, para a API não confirmar que ela existe.

<details>
<summary><b>▶️ Exemplo completo com <code>curl</code></b></summary>

<br/>

```bash
# 1. abrir duas contas
curl -s -X POST localhost:5080/accounts -H "Content-Type: application/json" \
  -d '{"holderName":"Maria","document":"529.982.247-25","password":"senha-da-maria"}'
curl -s -X POST localhost:5080/accounts -H "Content-Type: application/json" \
  -d '{"holderName":"João","document":"111.444.777-35","password":"senha-do-joao"}'

# 2. entrar como Maria
TOKEN=$(curl -s -X POST localhost:5080/auth/login -H "Content-Type: application/json" \
  -d '{"document":"529.982.247-25","password":"senha-da-maria"}' | jq -r .accessToken)

# 3. depositar R$ 1.000 na Maria
curl -s -X POST localhost:5080/accounts/{idMaria}/deposits -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" -H "Idempotency-Key: $(uuidgen)" -d '{"amount":1000}'

# 4. transferir R$ 250 para o João
curl -s -X POST localhost:5080/transfers -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" -H "Idempotency-Key: $(uuidgen)" \
  -d '{"fromAccountId":"{idMaria}","toAccountId":"{idJoao}","amount":250}'
```

No `docker compose`, a chave de administrador de desenvolvimento é `dev-admin-local`.

</details>

### ❌ Erros com código estável

Todo erro sai em `application/problem+json` ([RFC 9457](https://www.rfc-editor.org/rfc/rfc9457)) com um **`code`** que não muda. O cliente depende do código, não do texto:

```json
{
  "type": "https://github.com/MatheusBack/CarteiraDigital/blob/main/docs/erros.md#insufficient-funds",
  "title": "Saldo insuficiente.",
  "status": 422,
  "code": "insufficient-funds"
}
```

O catálogo completo está em **[docs/erros.md](docs/erros.md)**. Um teste garante que todo código que a API devolve está documentado ali, e vice-versa.

### 🔑 Idempotência: por que existe

O celular envia "transferir R$ 250", a rede cai e o app não sabe se deu certo. Se ele só reenviar, a Maria paga duas vezes. Com a `Idempotency-Key`:

| Situação | Resposta |
|---|---|
| Primeira vez com a chave `K` | Executa e responde normalmente |
| Mesma chave `K`, mesmo corpo | **Mesma resposta**, sem executar de novo (`Idempotency-Replayed: true`) |
| Mesma chave `K`, corpo diferente | `422 idempotency-key-reused` |
| 10 requisições simultâneas com `K` | Só uma executa. As outras esperam e recebem a mesma resposta |

A chave e a resposta são gravadas **na mesma transação** da operação: ou as duas acontecem, ou nenhuma.

### 🕵️ Antifraude simulado

Transferências **acima de R$ 1.000** consultam um serviço antifraude externo (WireMock):

| Antifraude | Resultado | HTTP |
|---|---|---|
| ✅ Aprova | Transferência concluída | `201` |
| ⛔ Recusa | Registrada como `denied`, nada se move | `422 transfer-denied` |
| ⏱️ Não responde em 2 s, ou dá erro | Registrada como `in_review`, nada se move | `202` |

Erros passageiros (500/503) são retentados até 2 vezes. No `docker compose`, o mock **recusa acima de R$ 3.000** e **demora 3 s para exatamente R$ 1.777,00**: dá para ver cada cenário na mão.

---

## 📏 Regras de negócio

| | Regra | Detalhe |
|:---:|---|---|
| 💵 | **Dinheiro exato** | Centavos em `long`. Nunca negativo. No máximo 2 casas decimais. Overflow detectado. |
| 🪪 | **CPF válido** | Dígitos verificadores conferidos; um CPF por conta; devolvido mascarado. |
| ➕ | **Depósito** | Maior que zero e até **R$ 50.000,00** por operação. |
| ➖ | **Saque** | Maior que zero e até o saldo disponível. |
| 🔁 | **Transferência** | Tudo ou nada: se qualquer regra falhar, **nenhuma** conta é alterada. |
| 📅 | **Limite diário** | **R$ 5.000,00** por dia em transferências enviadas, contando o **dia de Brasília**. |
| 🕵️ | **Antifraude** | Acima de R$ 1.000, a transferência precisa ser aprovada. |
| 🔑 | **Idempotência** | Depósito, saque e transferência têm efeito no máximo uma vez por chave. |
| 🔒 | **Conta bloqueada** | Não deposita, não saca, não envia e não recebe. |
| 🔐 | **Acesso** | Cada cliente só movimenta a própria conta. Senha com hash PBKDF2 (100 mil iterações). |
| 📒 | **Ledger** | Toda movimentação gera um lançamento imutável; o saldo sempre bate com a soma deles. |

---

## 🧪 Testes

```mermaid
flowchart BT
    U["🧩 Unitários + propriedade<br/><b>96</b> · ~4 s · sem banco"]
    A["🏛️ Arquitetura <b>5</b> · Contrato <b>3</b>"]
    I["🔌 Integração<br/><b>75</b> · API + Postgres real + WireMock"]
    M["🧬 Mutação<br/>Stryker.NET · <b>90,5%</b>"]
    L["⚡ Carga<br/>k6 · 200 usuários"]
    U --> A --> I --> M --> L
```

| Camada | Projeto | Testes | O que usa |
|---|---|:---:|---|
| 🧩 Unitários + propriedade | `Wallet.Domain.Tests` | **96** | Só o domínio: sem banco, sem HTTP, sem mocks |
| 🏛️ Arquitetura | `Wallet.Architecture.Tests` | **5** | Referências entre camadas e regras de código |
| 📜 Contrato | `Wallet.Contract.Tests` | **3** | [Contrato com o antifraude](tests/contracts/wallet-fraudapi.contract.json) |
| 🔌 Integração | `Wallet.Integration.Tests` | **75** | API real em memória, **PostgreSQL real**, WireMock e login JWT de verdade |
| 🧬 Mutação | Stryker.NET sobre `Wallet.Domain` | **90,5%** | Mínimo exigido: 80% |
| ⚡ Carga | [`tests/load/transfer.js`](tests/load/transfer.js) | 1 cenário | k6 + invariante conferida direto no banco |

<details>
<summary><b>📂 O que cada arquivo de teste cobre</b></summary>

<br/>

| Arquivo | Cobre |
|---|---|
| [`MoneyTests`](tests/Wallet.Domain.Tests/MoneyTests.cs) | Conversão, arredondamento, overflow, formato `R$ 1.234,56` |
| [`CpfTests`](tests/Wallet.Domain.Tests/Accounts/CpfTests.cs) | CPFs válidos e 11 tipos de CPF inválido |
| [`AccountTests`](tests/Wallet.Domain.Tests/Accounts/AccountTests.cs) | Abertura, depósito, saque, bloqueio e consistência do ledger |
| [`TransferServiceTests`](tests/Wallet.Domain.Tests/Transfers/TransferServiceTests.cs) | Transferência "tudo ou nada" e conservação do dinheiro |
| [`DailyLimitTests`](tests/Wallet.Domain.Tests/Transfers/DailyLimitTests.cs) | Limite exato, acumulado, virada de meia-noite e fuso horário |
| [`MoneyConservationTests`](tests/Wallet.Domain.Tests/Properties/MoneyConservationTests.cs) | **Propriedade:** 300 sequências aleatórias de 200 operações. Depois de cada passo, o dinheiro se conserva, ninguém fica negativo e o saldo bate com o ledger |
| [`ErrorCatalogTests`](tests/Wallet.Domain.Tests/ErrorCatalogTests.cs) · [`GuardClauseTests`](tests/Wallet.Domain.Tests/GuardClauseTests.cs) | Códigos e mensagens estáveis, argumentos nulos, mensagens das exceções (nasceram dos mutantes sobreviventes) |
| [`LayerDependencyTests`](tests/Wallet.Architecture.Tests/LayerDependencyTests.cs) · [`CodeRulesTests`](tests/Wallet.Architecture.Tests/CodeRulesTests.cs) | O domínio não depende de nada; a aplicação não depende da infraestrutura; nada de `DateTime.Now`, `Thread.Sleep` ou `double` para dinheiro |
| [`ContractTests`](tests/Wallet.Contract.Tests/ContractTests.cs) | O corpo enviado ao antifraude e os mapeamentos do WireMock seguem o contrato |
| [`AuthApiTests`](tests/Wallet.Integration.Tests/AuthApiTests.cs) | Login, senha fraca, mesma resposta para CPF inexistente e senha errada, ninguém mexe em conta alheia, rotas de admin |
| [`AccountsApiTests`](tests/Wallet.Integration.Tests/AccountsApiTests.cs) | Abertura, CPF duplicado, CPF mascarado, 401, 404, health checks |
| [`MovementsApiTests`](tests/Wallet.Integration.Tests/MovementsApiTests.cs) | Depósito, saque, bloqueio, validações e extrato paginado |
| [`TransfersApiTests`](tests/Wallet.Integration.Tests/TransfersApiTests.cs) | Transferência ponta a ponta, destino bloqueado, limite diário |
| [`IdempotencyTests`](tests/Wallet.Integration.Tests/IdempotencyTests.cs) | Repetição, chave reaproveitada, 10 requisições simultâneas com a mesma chave |
| [`FraudCheckTests`](tests/Wallet.Integration.Tests/FraudCheckTests.cs) | Aprovação, recusa, timeout de 2 s, retry após 500/503 |
| [`DatabaseGuardsTests`](tests/Wallet.Integration.Tests/DatabaseGuardsTests.cs) | `CHECK` de saldo, ledger imutável, reconciliação saldo × lançamentos |
| [`ConcurrencyTests`](tests/Wallet.Integration.Tests/ConcurrencyTests.cs) | 20 saques simultâneos, transferências opostas sem deadlock, 50 e 200 transferências ao mesmo tempo |
| [`ErrorCatalogTests`](tests/Wallet.Integration.Tests/ErrorCatalogTests.cs) (integração) | Todo código da API está em [docs/erros.md](docs/erros.md), e vice-versa |

</details>

### 🧬 Os testes pegam bugs de verdade?

Cobertura alta só diz que o código **executou**, não que algum teste **verificou** o resultado. Por isso o projeto roda o [Stryker.NET](https://stryker-mutator.io/): ele faz pequenas alterações no código (troca `<` por `<=`, apaga uma linha, esvazia um texto) e confere se algum teste falha.

| Rodada | Mutantes mortos | Sobreviventes | Mutation score |
|---|:---:|:---:|:---:|
| Primeira | 146 | 38 | 76,0% ❌ |
| Depois de escrever os testes que faltavam | **171** | 18 | **90,5%** ✅ |

Os sobreviventes da primeira rodada mostraram **buracos reais**: `<` nunca era testado com valores iguais, as mensagens de exceção não eram verificadas e guardas de argumento nulo podiam ser apagadas sem nenhum teste perceber.

<details>
<summary><b>Por que ainda sobram 18 mutantes?</b></summary>

<br/>

Eles foram analisados um a um:

- **16 em campos `static readonly`** (catálogo de erros, cultura `pt-BR`, fuso de Brasília). Os valores **são** testados, mas o campo é inicializado uma única vez por processo, antes de o Stryker ativar o mutante.
- **2 equivalentes**: o `checked` numa conversão `decimal → long`, que já lança `OverflowException` sem ele, e uma guarda nula repetida logo em seguida por outra.

Um ramo defensivo inalcançável (o crédito falhar depois do débito) está marcado com `// Stryker disable once` e tem a justificativa ao lado.

</details>

Antes do Stryker, a mesma ideia foi testada à mão, introduzindo **bugs de propósito**:

| Bug introduzido | Testes que falharam |
|---|:---:|
| Saque: `amount > Balance` virou `amount >= Balance` | 1 ✅ |
| Limite diário: `<=` virou `<` | 6 ✅ |
| Limite contado no dia **UTC** em vez do dia de Brasília | 2 ✅ |
| Removida a verificação de destino bloqueado | 1 ✅ |

### 🐞 Bugs que a própria suíte encontrou

| Sintoma | Causa | Correção |
|---|---|---|
| `POST` e `GET` da mesma conta com horários diferentes | O .NET tem precisão de 100 ns; o PostgreSQL guarda microssegundos | Relógio da API com a precisão do banco ([`PostgresPrecisionTimeProvider`](src/Wallet.Api/Http/PostgresPrecisionTimeProvider.cs)) |
| `500` com 200 transferências simultâneas | Pool do Npgsql (100) do mesmo tamanho do `max_connections` do Postgres (100) | Pool limitado a 40 conexões |
| Teste de antifraude contando chamadas a mais, às vezes | A chamada lenta de um teste anterior chegava ao log do WireMock depois do reset | Contar só as chamadas da conta do próprio teste |

### ✍️ Boas práticas

- **O nome do teste descreve o comportamento**: `Concurrent_withdrawals_never_spend_more_than_the_balance`.
- **Testes de borda**: exatamente no limite e 1 centavo acima. São eles que pegam `>` trocado por `>=`.
- **Banco de verdade**: nada de banco "em memória". Constraints, travas e transações só existem no Postgres real.
- **Testes independentes**: o banco é limpo antes de cada teste ([Respawn](https://github.com/jbogard/Respawn)), então a ordem não importa.
- **Mocks só nas bordas**: o único serviço falso é o antifraude externo (WireMock, via HTTP de verdade).
- **Sem relógio real**: tempo controlado com `TimeProvider` / `FakeTimeProvider`, e um teste de arquitetura impede `DateTime.Now`.

---

## 🔧 Como funciona

```mermaid
flowchart LR
    C([Cliente / Scalar]) -->|JWT| API[Wallet.Api<br/>Minimal APIs]
    API --> APP[Wallet.Application<br/>casos de uso]
    APP --> DOM[Wallet.Domain<br/>regras puras]
    APP --> INF[Wallet.Infrastructure<br/>EF Core · HTTP · PBKDF2]
    INF --> PG[(PostgreSQL 18)]
    INF -->|timeout 2 s + retry| AF[Antifraude<br/>WireMock]
```

<details>
<summary><b>🔄 O caminho de uma transferência</b></summary>

<br/>

```mermaid
sequenceDiagram
    participant C as Cliente
    participant API
    participant DB as Postgres
    participant AF as Antifraude

    C->>API: POST /transfers (Bearer + Idempotency-Key: K)
    API->>API: o token é do dono da conta de origem?
    API->>DB: BEGIN + reserva a chave K
    alt K já foi usada
        DB-->>C: mesma resposta de antes
    else chave nova
        opt valor > R$ 1.000
            API->>AF: aprovar? (máx. 2 s)
        end
        API->>DB: SELECT ... FOR UPDATE nas 2 contas (ordem por id)
        API->>API: regras do domínio (saldo, bloqueio, limite)
        API->>DB: saldos + 2 lançamentos + transferência + resposta de K
        API->>DB: COMMIT
        API-->>C: 201 Created
    end
```

- **Antifraude antes da trava:** uma chamada HTTP lenta nunca segura uma linha travada no banco.
- **Travas sempre na mesma ordem:** A→B e B→A ao mesmo tempo esperam uma pela outra em vez de travar para sempre (*deadlock*). Há um teste para isso.

</details>

### 🛡️ O banco também se defende

| Se o código deixar passar… | …o PostgreSQL recusa com |
|---|---|
| Saldo negativo | `CHECK (balance_cents >= 0)` |
| Lançamento com valor zero ou negativo | `CHECK (amount_cents > 0)` |
| Alteração de um lançamento | Trigger que bloqueia `UPDATE` em `ledger_entries` |
| Duas contas com o mesmo CPF | Índice único |
| Transferência para si mesmo | `CHECK (from_account_id <> to_account_id)` |

---

## 🔄 CI/CD

A cada push e pull request, o **[CI](.github/workflows/ci.yml)** roda, nesta ordem:

```mermaid
flowchart LR
    V[🔍 pacotes<br/>vulneráveis] --> B[🏗️ build<br/>avisos = erro] --> F[🎨 formatação] --> T[🧪 unitários<br/>arquitetura<br/>contrato] --> I[🔌 integração<br/>Postgres] --> G{📈 cobertura<br/>≥ 90%?}
    G -->|sim| OK([✅])
    G -->|não| X([❌ bloqueia])
```

| Workflow | Quando | O que faz |
|---|---|---|
| 🧬 [`mutation-pr.yml`](.github/workflows/mutation-pr.yml) | PR que mexe no domínio | Stryker só nos arquivos alterados; falha abaixo de 80% |
| 🌙 [`mutation-nightly.yml`](.github/workflows/mutation-nightly.yml) | Toda noite | Stryker no domínio inteiro, com relatório HTML |
| ⚡ [`load.yml`](.github/workflows/load.yml) | Push na `main` e manual | Sobe API + Postgres, roda o k6 e confere no banco se cada saldo bate com o ledger |
| 🔐 [`codeql.yml`](.github/workflows/codeql.yml) | Push, PR e semanal | Análise de segurança do código |
| 🔁 [`flaky-weekly.yml`](.github/workflows/flaky-weekly.yml) | Semanal | Roda a integração 20× e abre uma issue com os testes instáveis |
| 📝 [`pr-title.yml`](.github/workflows/pr-title.yml) | PR | Título no padrão Conventional Commits (`feat:`, `fix:`, `test:`) |
| 🚀 [`release.yml`](.github/workflows/release.yml) | Push na `main` | release-please (versão + CHANGELOG) e imagem no GHCR com SBOM e assinatura cosign |
| 📊 [`pages.yml`](.github/workflows/pages.yml) | Push na `main` | Relatório de cobertura no GitHub Pages |
| 🤖 [`dependabot.yml`](.github/dependabot.yml) | Semanal | Atualiza pacotes NuGet, actions e a imagem base do Docker |

> ⚙️ Alguns workflows dependem de opções em **Settings** (Pages, permissão para o Actions abrir PR, proteção da `main`). O passo a passo está em **[docs/configuracao-github.md](docs/configuracao-github.md)**.

---

## 🧠 Decisões técnicas

| Decisão | Por quê |
|---|---|
| **Centavos em `long`** | `0.1 + 0.2 != 0.3` em `double`. Inteiros são exatos e simples, e o overflow é detectado (`checked`). |
| **`Result` para regras, exceção para bugs** | "Saldo insuficiente" é um resultado esperado, não uma exceção. |
| **Trava pessimista ordenada** (`FOR UPDATE`) | Comportamento previsível sob disputa e sem deadlock, em vez de "tentar de novo" com concorrência otimista. |
| **Idempotência no banco, na mesma transação** | Se a operação falhar no meio, a chave também é desfeita: não existe "chave usada sem efeito". |
| **Antifraude fora da transação de saldo** | HTTP lento não pode segurar travas. Timeout total de 2 s com retry (Polly). |
| **Testcontainers em vez de banco em memória** | EF InMemory e SQLite não têm `FOR UPDATE`, nem `CHECK` com o mesmo comportamento, nem triggers. |
| **Domínio mapeado direto no EF Core** | Sem classes de persistência duplicadas; o domínio continua sem referência ao EF. |
| **Problem Details com `code` estável** | Clientes dependem do código, não do texto. |
| **JWT curto + PBKDF2** | Token de 15 min, com chave vinda do ambiente (sem chave, a API não sobe). Senha com salt e comparação em tempo constante. |
| **Avisos são erros** | Analisadores do .NET + `TreatWarningsAsErrors`. Pacote vulnerável também quebra o build. |
| **Propriedade, arquitetura e contrato escritos à mão** | Menos dependências e o mesmo efeito para um domínio deste tamanho. FsCheck, ArchUnitNET e Pact ficam como próximos passos. |
| **Imagem *chiseled*** | Sem shell nem gerenciador de pacotes, roda como usuário não-root. |

O desenho completo (requisitos, modelo de dados, estratégia de testes e ADRs) está em **[PROJETO.md](PROJETO.md)**.

---

## 📂 Estrutura

```
CarteiraDigital/
├── src/
│   ├── Wallet.Domain/              # regras de negócio puras (sem banco, sem HTTP)
│   ├── Wallet.Application/         # casos de uso, idempotência, interfaces
│   ├── Wallet.Infrastructure/      # EF Core + Postgres, migrations, antifraude, hash de senha
│   └── Wallet.Api/                 # Minimal APIs, JWT, Problem Details, OpenAPI, Dockerfile
├── tests/
│   ├── Wallet.Domain.Tests/        # unitários + propriedade
│   ├── Wallet.Architecture.Tests/  # dependências entre camadas e regras de código
│   ├── Wallet.Contract.Tests/      # contrato com o antifraude
│   ├── Wallet.Integration.Tests/   # API + Postgres real + WireMock
│   ├── contracts/                  # contrato carteira ↔ antifraude (JSON)
│   ├── load/                       # teste de carga (k6)
│   └── wiremock/                   # respostas do antifraude simulado
├── docs/
│   ├── erros.md                    # catálogo de erros da API
│   └── configuracao-github.md      # o que ligar em Settings no GitHub
├── .github/                        # 8 workflows + Dependabot
├── docker-compose.yml              # Postgres + antifraude (+ API com --profile app)
├── Directory.Build.props           # regras de build para todos os projetos
├── Directory.Packages.props        # versões de pacotes centralizadas
└── PROJETO.md                      # documento de design completo
```

---

## 🧰 Stack

| Área | Tecnologias |
|---|---|
| **Aplicação** | .NET 10 · ASP.NET Core Minimal APIs · EF Core 10 + Npgsql · PostgreSQL 18 · Polly · JWT · Scalar (OpenAPI) |
| **Testes** | xUnit v3 (Microsoft Testing Platform) · Shouldly · Testcontainers · Respawn · WireMock.Net · FakeTimeProvider · Stryker.NET · k6 |
| **Entrega** | GitHub Actions · Docker (imagem *chiseled*) · GHCR · release-please · cosign · SBOM · CodeQL · Dependabot · GitHub Pages |

---

## 🗺️ Roadmap

| Fase | Entrega | |
|---|---|:---:|
| **1. Fundação** | Build rigoroso, `Money`, `Cpf`, `Account`, ledger, `TransferService`, limite no fuso de Brasília, CI | ✅ |
| **2. API e integração** | Minimal APIs, PostgreSQL + migrations + constraints, idempotência, antifraude com WireMock, Testcontainers + Respawn | ✅ |
| **3. Testes avançados** | Propriedade, concorrência sob carga, arquitetura, contrato, mutação como gate | ✅ |
| **4. Entrega** | Autenticação, Dockerfile + compose, k6 com invariante, release assinada, CodeQL, Pages, testes instáveis | ✅ |

**Próximos passos:** FsCheck (com *shrinking*), ArchUnitNET e PactNet no lugar das versões manuais · snapshot do OpenAPI com Verify · Pix simulado com webhooks · testes de caos com Toxiproxy.

---

<div align="center">

Feito como projeto de portfólio por **[Matheus Back](https://github.com/MatheusBack)** · Arquitetura detalhada em **[PROJETO.md](PROJETO.md)**

</div>
