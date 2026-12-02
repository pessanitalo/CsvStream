#!/usr/bin/env bash
# Roda o benchmark com 256m, 512m e 1g, um de cada vez, e salva a saída em images/results/.
set -uo pipefail
cd "$(dirname "$0")"

if [ ! -f ../data/customers.csv ]; then
  echo "Falta data/customers.csv. Gere com a opção 1 do menu ou com o comando generate." >&2
  exit 2
fi

COMPOSE="podman-compose -f compose.memory.yaml"
mkdir -p results
OUT="results/$(date +%Y%m%d-%H%M%S).txt"

$COMPOSE build app-256m || exit 1

for service in app-256m app-512m app-1g; do
  echo "=== $service ===" | tee -a "$OUT"
  $COMPOSE run --rm "$service" 2>&1 | tee -a "$OUT"
  echo | tee -a "$OUT"
done

echo "Resultado salvo em images/$OUT"
