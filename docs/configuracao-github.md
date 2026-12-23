# ⚙️ Configuração do repositório no GitHub

Os workflows em [`.github/workflows`](../.github/workflows) já declaram as permissões de que precisam e **não usam nenhum secret** além do `GITHUB_TOKEN` automático. Ainda assim, algumas opções só podem ser ligadas na tela de **Settings** do repositório. Faça uma vez, na ordem abaixo.

> Caminho base: **https://github.com/MatheusBack/CarteiraDigital/settings**

---

## ✅ Obrigatório

### 1. Permitir que o Actions abra pull requests (release-please)

**Settings → Actions → General → Workflow permissions**

- [ ] Marque **"Allow GitHub Actions to create and approve pull requests"**.
- Em *Workflow permissions*, pode deixar **"Read repository contents and packages permissions"**: cada workflow pede só o que precisa (`permissions:` no próprio arquivo).

Sem isso, o [`release.yml`](../.github/workflows/release.yml) falha com `GitHub Actions is not permitted to create or approve pull requests`.

### 2. Ligar o GitHub Pages pelo Actions

**Settings → Pages → Build and deployment**

- [ ] Em **Source**, escolha **GitHub Actions** (e não "Deploy from a branch").

O [`pages.yml`](../.github/workflows/pages.yml) publica o relatório de cobertura em `https://matheusback.github.io/CarteiraDigital/`. O ambiente `github-pages` é criado sozinho na primeira execução.

### 3. Conferir se o Actions está liberado

**Settings → Actions → General → Actions permissions**

- [ ] **"Allow all actions and reusable workflows"** (padrão). Os workflows usam actions de terceiros: `googleapis/release-please-action`, `amannn/action-semantic-pull-request`, `docker/*`, `sigstore/cosign-installer` e `anchore/sbom-action`.

---

## 👍 Recomendado

### 4. Proteger a `main`

**Settings → Rules → Rulesets → New branch ruleset** (ou **Settings → Branches → Add branch protection rule**)

- Alvo: `main`
- [ ] **Require a pull request before merging**
- [ ] **Require status checks to pass**, adicionando:
  - `Build, formatação e testes` (CI)
  - `titulo` (título do PR no padrão Conventional Commits)
- [ ] **Block force pushes**

> ⚠️ **Não marque como obrigatório** o check `Stryker nos arquivos alterados`: ele só roda em PRs que mexem no domínio. Nos outros PRs ele nunca aparece e o merge ficaria travado esperando.
>
> ⚠️ PRs abertos pelo release-please usam o `GITHUB_TOKEN`, e o GitHub **não dispara workflows** para eventos criados por esse token. O PR de release fica sem os checks. Num projeto solo, a saída mais simples é colocar você mesmo na lista de **bypass** do ruleset, para fazer o merge desse PR.

### 5. Segurança do código

**Settings → Code security** (ou *Code security and analysis*)

- [ ] **Dependabot alerts**: ligado
- [ ] **Dependabot security updates**: ligado. As atualizações semanais de versão já vêm do [`dependabot.yml`](../.github/dependabot.yml).
- [ ] **Code scanning → CodeQL**: deixe o *default setup* **desligado**. O projeto usa o setup avançado ([`codeql.yml`](../.github/workflows/codeql.yml)), e os dois juntos entram em conflito.

### 6. Deixar a imagem Docker pública (depois da primeira release)

Na primeira release, o [`release.yml`](../.github/workflows/release.yml) publica `ghcr.io/matheusback/carteiradigital`. Pacotes novos nascem **privados**.

**Perfil → Packages → carteiradigital → Package settings → Danger Zone → Change visibility → Public**

Assim qualquer pessoa consegue rodar `docker pull ghcr.io/matheusback/carteiradigital:latest`.

### 7. Issues ligadas

**Settings → General → Features**

- [ ] **Issues** marcado (padrão). O [`flaky-weekly.yml`](../.github/workflows/flaky-weekly.yml) abre uma issue quando encontra testes instáveis.

---

## 🔍 Como conferir se deu certo

| O que | Onde ver | Esperado |
|---|---|---|
| CI | Aba **Actions → CI** | ✅ verde no último push |
| Release | Aba **Pull requests** | Um PR "chore(main): release x.y.z" aberto pelo `github-actions` |
| Pages | **Settings → Pages** | "Your site is live at …" |
| Mutação | **Actions → Mutação (noturna, completa)** → *Run workflow* | ✅ com nota ≥ 80% |
| Carga | **Actions → Carga (k6)** → *Run workflow* | ✅ e "Contas com saldo diferente do ledger: 0" |
| CodeQL | Aba **Security → Code scanning** | Nenhum alerta aberto |

Os workflows agendados (mutação, testes instáveis, CodeQL) e os manuais (`workflow_dispatch`) podem ser disparados na hora pelo botão **Run workflow** da aba Actions.
