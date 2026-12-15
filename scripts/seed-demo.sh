#!/usr/bin/env bash
# Demo data seed for a full end-to-end walkthrough.
#
# Usage:
#   API_URL=https://gelyx-labs-api.onrender.com/api/v1 \
#   ADMIN_EMAIL=admin@gelyx.com ADMIN_PASSWORD='***' ./scripts/seed-demo.sh
#
# Creates (through the real API, so all business rules apply):
#   - 3 leads with different states (one with a structured cotizador quote)
#   - 1 client project + intake for the quoted lead
#   - 1 final quote sent for signature
# Requires: curl, python3.
set -euo pipefail

API_URL="${API_URL:-http://localhost:5000/api/v1}"
ADMIN_EMAIL="${ADMIN_EMAIL:-}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:-}"

json() { python3 -c "import sys,json; d=json.load(sys.stdin); print(d$1)"; }

echo "== creando leads =="
LEAD_QUOTE=$(curl -s -X POST "$API_URL/leads" -H "Content-Type: application/json" -d '{
  "name":"María López","email":"maria.demo@example.com","phone":"5512345678","company":"Panadería La Espiga",
  "message":"Quiero una tienda en línea para vender pan artesanal.","projectType":"ecommerce","privacyAccepted":true,
  "source":"demo-seed",
  "quote":{"packageId":"ecommerce","extras":[{"id":"seo"},{"id":"dominio-com"}],"scope":["Hasta 15 productos","Carrito y checkout"],
           "supportPlanId":"negocio","annualSupport":true,"currency":"MXN"}}')
LEAD_ID=$(echo "$LEAD_QUOTE" | json "['id']")
echo "lead cotizado: $LEAD_ID"

curl -s -o /dev/null -X POST "$API_URL/leads" -H "Content-Type: application/json" -d '{
  "name":"Carlos Ruiz","email":"carlos.demo@example.com","phone":"5598765432",
  "message":"Necesito una landing para mi consultorio dental.","projectType":"landing","privacyAccepted":true,"source":"demo-seed"}'

curl -s -o /dev/null -X POST "$API_URL/leads" -H "Content-Type: application/json" -d '{
  "name":"Ana Torres","email":"ana.demo@example.com","company":"Hotel Vista Mar",
  "message":"Queremos un sistema de reservaciones para el hotel.","projectType":"sistema","privacyAccepted":true,"source":"demo-seed"}'

if [ -z "$ADMIN_EMAIL" ] || [ -z "$ADMIN_PASSWORD" ]; then
  echo "ADMIN_EMAIL/ADMIN_PASSWORD no definidos: se crean solo los leads." >&2
  exit 0
fi

echo "== login admin =="
TOKEN=$(curl -s -X POST "$API_URL/auth/login" -H "Content-Type: application/json" \
  -d "{\"email\":\"$ADMIN_EMAIL\",\"password\":\"$ADMIN_PASSWORD\"}" | json "['accessToken']")

echo "== proyecto de cliente + insumos =="
PROJECT=$(curl -s -X POST "$API_URL/client-projects" -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" -d "{\"leadId\":\"$LEAD_ID\"}")
PROJECT_ID=$(echo "$PROJECT" | json "['id']")
echo "proyecto: $PROJECT_ID ($(echo "$PROJECT" | json "['folio']"))"

echo "== cotización final enviada a firma =="
QUOTE=$(curl -s -X POST "$API_URL/client-projects/$PROJECT_ID/final-quotes" -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" -d '{
    "items":[{"concept":"Tienda en línea","quantity":1,"unitPrice":9990},{"concept":"SEO inicial","quantity":1,"unitPrice":1200}],
    "taxRate":16,"depositAmount":5595,"conditions":"50% anticipo, 30% primera revisión, 20% entrega."}')
QUOTE_ID=$(echo "$QUOTE" | json "['id']")
curl -s -o /dev/null -X POST "$API_URL/client-projects/final-quotes/$QUOTE_ID/send" -H "Authorization: Bearer $TOKEN"

echo
echo "Listo. Entra al admin para dar seguimiento:"
echo "  leads:            /dashboard/leads"
echo "  proyecto:         /dashboard/client-projects"
echo "  cotización final: $QUOTE_ID ($(echo "$QUOTE" | json "['folio']"))"
