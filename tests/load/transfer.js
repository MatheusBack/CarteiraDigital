// Teste de carga das transferências (PROJETO.md, seção 8.10).
// Fase de preparação: abre contas, faz login e deposita. Carga: transferências aleatórias em paralelo.
// No fim (teardown), confere a invariante de conservação pela própria API: a soma dos saldos não muda.
import http from "k6/http";
import { check, fail } from "k6";

const API = __ENV.API || "http://localhost:5080";
const P95_MS = Number(__ENV.P95_MS || 50);
const ACCOUNT_COUNT = 20;
const INITIAL_BALANCE = 5000; // reais por conta
const PASSWORD = "senha-forte-123";
// 201 concluída, 202 em análise, 422 regra de negócio (saldo, limite diário). São respostas válidas sob carga.
const EXPECTED_STATUSES = [201, 202, 422];
const JSON_HEADERS = { "Content-Type": "application/json" };

export const options = {
  scenarios: {
    transfers: {
      executor: "ramping-vus",
      stages: [
        { duration: "30s", target: 200 },
        { duration: "1m", target: 200 },
        { duration: "15s", target: 0 },
      ],
    },
  },
  thresholds: {
    http_req_failed: ["rate<0.01"],
    "http_req_duration{name:transfer}": [`p(95)<${P95_MS}`],
  },
};

function uuid() {
  return "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx".replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    return (c === "x" ? r : (r & 0x3) | 0x8).toString(16);
  });
}

// CPF válido gerado com os dígitos verificadores calculados.
function cpf() {
  let digits;
  do {
    digits = Array.from({ length: 9 }, () => Math.floor(Math.random() * 10));
  } while (new Set(digits).size === 1);
  for (let length = 9; length <= 10; length++) {
    let sum = 0;
    for (let i = 0; i < length; i++) sum += digits[i] * (length + 1 - i);
    const rest = sum % 11;
    digits.push(rest < 2 ? 0 : 11 - rest);
  }
  return digits.join("");
}

function authHeaders(token) {
  return { ...JSON_HEADERS, Authorization: `Bearer ${token}` };
}

export function setup() {
  const accounts = [];
  for (let i = 0; i < ACCOUNT_COUNT; i++) {
    const document = cpf();
    const opened = http.post(
      `${API}/accounts`,
      JSON.stringify({ holderName: `Cliente ${i}`, document, password: PASSWORD }),
      { headers: JSON_HEADERS },
    );
    if (opened.status !== 201) fail(`abertura de conta falhou: ${opened.status} ${opened.body}`);
    const id = opened.json("id");

    const login = http.post(
      `${API}/auth/login`,
      JSON.stringify({ document, password: PASSWORD }),
      { headers: JSON_HEADERS },
    );
    if (login.status !== 200) fail(`login falhou: ${login.status}`);
    const token = login.json("accessToken");

    const deposit = http.post(
      `${API}/accounts/${id}/deposits`,
      JSON.stringify({ amount: INITIAL_BALANCE }),
      { headers: { ...authHeaders(token), "Idempotency-Key": uuid() } },
    );
    if (deposit.status !== 200) fail(`depósito inicial falhou: ${deposit.status}`);

    accounts.push({ id, token });
  }
  return { accounts };
}

export default function (data) {
  const from = Math.floor(Math.random() * data.accounts.length);
  const to = (from + 1 + Math.floor(Math.random() * (data.accounts.length - 1))) % data.accounts.length;
  const amount = 1 + Math.floor(Math.random() * 200);

  const res = http.post(
    `${API}/transfers`,
    JSON.stringify({
      fromAccountId: data.accounts[from].id,
      toAccountId: data.accounts[to].id,
      amount,
    }),
    {
      headers: { ...authHeaders(data.accounts[from].token), "Idempotency-Key": uuid() },
      tags: { name: "transfer" },
      // Sem isto, o k6 contaria 422 como falha de HTTP. 422 é regra de negócio, não erro da API.
      responseCallback: http.expectedStatuses(...EXPECTED_STATUSES),
    },
  );
  check(res, { "resposta esperada": (r) => EXPECTED_STATUSES.includes(r.status) });
}

export function teardown(data) {
  // Soma em centavos (inteiros): somar reais em ponto flutuante (ex.: 4873.21 + ...) pode dar 99999.99999999999.
  let totalCents = 0;
  for (const account of data.accounts) {
    const res = http.get(`${API}/accounts/${account.id}`, { headers: authHeaders(account.token) });
    if (res.status !== 200) fail(`não foi possível ler a conta ${account.id}: ${res.status}`);
    totalCents += Math.round(res.json("balance") * 100);
  }

  const expectedCents = ACCOUNT_COUNT * INITIAL_BALANCE * 100;
  if (totalCents !== expectedCents) {
    fail(`invariante violada: soma dos saldos = ${totalCents / 100}, esperado ${expectedCents / 100}`);
  }
}
