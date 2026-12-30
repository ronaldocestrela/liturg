#!/usr/bin/env bash
set -euo pipefail

# Gera scripts SQL idempotentes para aplicação segura pré-deploy no SQL Server (ADR-0040).
# Uso: ./scripts/generate-migration-scripts.sh [diretorio-saida]

OUTPUT_DIR="${1:-artifacts/migrations}"
STARTUP_PROJECT="src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj"

mkdir -p "${OUTPUT_DIR}"

generate_script() {
  local module_name="$1"
  local project_path="$2"
  local context_name="$3"
  local output_file="${OUTPUT_DIR}/${module_name}.idempotent.sql"

  echo "Gerando script SQL idempotente para ${context_name} -> ${output_file}"
  dotnet ef migrations script \
    --idempotent \
    --no-build \
    --project "${project_path}" \
    --startup-project "${STARTUP_PROJECT}" \
    --context "${context_name}" \
    --output "${output_file}"
}

generate_script "01-liturgy" "src/Modules/Liturgy/Liturg.Modules.Liturgy.Infrastructure/Liturg.Modules.Liturgy.Infrastructure.csproj" "LiturgyDbContext"
generate_script "02-rosary" "src/Modules/Rosary/Liturg.Modules.Rosary.Infrastructure/Liturg.Modules.Rosary.Infrastructure.csproj" "RosaryDbContext"
generate_script "03-prayers" "src/Modules/Prayers/Liturg.Modules.Prayers.Infrastructure/Liturg.Modules.Prayers.Infrastructure.csproj" "PrayersDbContext"
generate_script "04-account" "src/Modules/Account/Liturg.Modules.Account.Infrastructure/Liturg.Modules.Account.Infrastructure.csproj" "AccountDbContext"
generate_script "05-subscriptions" "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Infrastructure/Liturg.Modules.Subscriptions.Infrastructure.csproj" "SubscriptionsDbContext"
generate_script "06-assistant" "src/Modules/Assistant/Liturg.Modules.Assistant.Infrastructure/Liturg.Modules.Assistant.Infrastructure.csproj" "AssistantDbContext"
generate_script "07-backoffice" "src/Modules/Backoffice/Liturg.Modules.Backoffice.Infrastructure/Liturg.Modules.Backoffice.Infrastructure.csproj" "BackofficeDbContext"
generate_script "08-bible" "src/Modules/Bible/Liturg.Modules.Bible.Infrastructure/Liturg.Modules.Bible.Infrastructure.csproj" "BibleDbContext"
generate_script "09-audio" "src/Modules/Audio/Liturg.Modules.Audio.Infrastructure/Liturg.Modules.Audio.Infrastructure.csproj" "AudioDbContext"

echo "Scripts idempotentes gerados com sucesso em ${OUTPUT_DIR}."
