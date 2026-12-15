#!/usr/bin/env bash
# Publica la web comercial en s3://masquecitas-web e invalida la caché de CloudFront.
# Uso: AWS_PROFILE=reservarte bash web-comercial/desplegar.sh
# La infraestructura se crea una vez con web-comercial/infra/crear-infra.sh.
set -euo pipefail
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUCKET=masquecitas-web
DOMINIO=masquecitas.com

# HTML: sin caché larga, para que los cambios se vean enseguida.
aws s3 sync "$DIR" "s3://$BUCKET" --delete --only-show-errors --exclude '*' --include '*.html' \
  --content-type 'text/html; charset=utf-8' --cache-control 'public, max-age=300'
# Resto (CSS, SVG, fuentes y licencias): caché de un día.
aws s3 sync "$DIR" "s3://$BUCKET" --delete --only-show-errors --exclude '*.html' --exclude '*.sh' --exclude 'infra/*' \
  --cache-control 'public, max-age=86400'

DIST=$(aws cloudfront list-distributions \
  --query "DistributionList.Items[?contains(Aliases.Items || \`[]\`, '$DOMINIO')].Id | [0]" --output text)
aws cloudfront create-invalidation --distribution-id "$DIST" --paths '/*' \
  --query 'Invalidation.[Id,Status]' --output text
echo "Publicada en https://$DOMINIO"
