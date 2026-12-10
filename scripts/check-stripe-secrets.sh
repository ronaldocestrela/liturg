#!/usr/bin/env bash
# Verifica se há chaves reais da Stripe (sk_live_, sk_test_, rk_live_, rk_test_, whsec_)
# no código-fonte ou na área de staging do Git (ADR-0050).
#
# Uso:
#   ./scripts/check-stripe-secrets.sh           # Verifica todos os arquivos rastreados (CI)
#   ./scripts/check-stripe-secrets.sh --staged  # Verifica apenas arquivos staged (pre-commit)
#
# Para ativar o hook local neste clone:
#   git config core.hooksPath .githooks

set -euo pipefail

# Chaves reais da Stripe possuem >= 16 caracteres alfanuméricos após o prefixo.
# Fixtures sintéticas curtas em testes (ex.: sk_test_123, whsec_abc) não disparam falso positivo.
readonly PATTERN='((sk|rk)_(live|test)_[A-Za-z0-9]{16,}|whsec_[A-Za-z0-9]{16,})'

mode="${1:-all}"
found=0

scan_stream() {
  local label="$1"
  local matches
  matches="$(grep -nE "${PATTERN}" || true)"
  if [[ -n "${matches}" ]]; then
    echo "ERRO: possível segredo Stripe detectado em ${label}:" >&2
    # Mascara o valor detectado na saída para evitar vazamento em logs de terminal/CI.
    echo "${matches}" | sed -E "s/${PATTERN}/[REDACTED_STRIPE_SECRET]/g" >&2
    found=1
  fi
}

if [[ "${mode}" == "--staged" ]]; then
  while IFS= read -r -d '' file; do
    # Ignora arquivos removidos ou binários
    if [[ ! -f "${file}" ]]; then
      continue
    fi
    git show ":${file}" 2>/dev/null | scan_stream "${file} (staged)"
  done < <(git diff --cached --name-only --diff-filter=ACM -z)
elif [[ "${mode}" == "--file" ]]; then
  target_file="${2:-}"
  if [[ -z "${target_file}" || ! -f "${target_file}" ]]; then
    echo "Uso: $0 --file <caminho>" >&2
    exit 2
  fi
  scan_stream "${target_file}" < "${target_file}"
else
  while IFS= read -r -d '' file; do
    if [[ ! -f "${file}" ]]; then
      continue
    fi
    scan_stream "${file}" < "${file}"
  done < <(git ls-files -z)
fi

if [[ "${found}" -ne 0 ]]; then
  echo "" >&2
  echo "Commit/build bloqueado (ADR-0050): remova chaves Stripe do código e armazene-as apenas em .env / cofre de segredos." >&2
  exit 1
fi

echo "Verificação de segredos Stripe concluída sem ocorrências."
