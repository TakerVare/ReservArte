#!/usr/bin/env bash
# Crea la infraestructura de la web comercial en la cuenta ReservArte (1an3cktg9w0).
#
#   S3 privado (eu-south-2) ← CloudFront con OAC ← masquecitas.com y www.masquecitas.com
#   Certificado de ACM en us-east-1 (lo exige CloudFront), validado por DNS en Route 53.
#   www redirige a masquecitas.com con una CloudFront Function.
#
# Uso: AWS_PROFILE=reservarte bash web-comercial/infra/crear-infra.sh
# Es idempotente: si un recurso ya existe, lo reutiliza. Necesita una sesión de SSO activa
# (aws sso login --profile reservarte --use-device-code).
set -euo pipefail

DOMINIO=masquecitas.com
WWW=www.$DOMINIO
BUCKET=masquecitas-web
REGION=eu-south-2
ZONA=$(aws route53 list-hosted-zones-by-name --dns-name "$DOMINIO." \
  --query "HostedZones[?Name=='$DOMINIO.'].Id | [0]" --output text | sed 's|/hostedzone/||')
ZONA_CLOUDFRONT=Z2FDTNDATAQYW2           # zona fija de los alias a CloudFront
CACHE_OPTIMIZADA=658327ea-f89d-4fab-a63d-7e88639e58f6   # política gestionada CachingOptimized
CABECERAS_SEGURIDAD=67f7725c-6f97-4210-82d7-5512b31e9d03 # política gestionada SecurityHeadersPolicy
TRABAJO=$(mktemp -d); trap 'rm -rf "$TRABAJO"' EXIT
log() { printf '\n== %s\n' "$*"; }

log "1. Bucket privado s3://$BUCKET ($REGION)"
if ! aws s3api head-bucket --bucket "$BUCKET" 2>/dev/null; then
  aws s3api create-bucket --bucket "$BUCKET" --region "$REGION" \
    --create-bucket-configuration LocationConstraint="$REGION" >/dev/null
fi
aws s3api put-public-access-block --bucket "$BUCKET" --public-access-block-configuration \
  BlockPublicAcls=true,IgnorePublicAcls=true,BlockPublicPolicy=true,RestrictPublicBuckets=true
aws s3api put-bucket-ownership-controls --bucket "$BUCKET" \
  --ownership-controls 'Rules=[{ObjectOwnership=BucketOwnerEnforced}]'
aws s3api put-bucket-encryption --bucket "$BUCKET" --server-side-encryption-configuration \
  '{"Rules":[{"ApplyServerSideEncryptionByDefault":{"SSEAlgorithm":"AES256"}}]}'

log "2. Certificado de ACM (us-east-1) para $DOMINIO y $WWW"
CERT=$(aws acm list-certificates --region us-east-1 \
  --query "CertificateSummaryList[?DomainName=='$DOMINIO'].CertificateArn | [0]" --output text)
if [[ "$CERT" == "None" ]]; then
  CERT=$(aws acm request-certificate --region us-east-1 --domain-name "$DOMINIO" \
    --subject-alternative-names "$WWW" --validation-method DNS --key-algorithm RSA_2048 \
    --query CertificateArn --output text)
  sleep 10   # ACM tarda unos segundos en publicar los registros de validación
fi
aws acm describe-certificate --region us-east-1 --certificate-arn "$CERT" \
  --query 'Certificate.DomainValidationOptions[].ResourceRecord' --output json \
  | python3 -c '
import json,sys
regs={(r["Name"],r["Value"]) for r in json.load(sys.stdin)}
print(json.dumps({"Changes":[{"Action":"UPSERT","ResourceRecordSet":{"Name":n,"Type":"CNAME","TTL":300,
  "ResourceRecords":[{"Value":v}]}} for n,v in sorted(regs)]}))' > $TRABAJO/validacion-acm.json
aws route53 change-resource-record-sets --hosted-zone-id "$ZONA" \
  --change-batch file://$TRABAJO/validacion-acm.json --query ChangeInfo.Status --output text
echo "Esperando a que ACM emita el certificado (suele tardar 2-5 min)…"
aws acm wait certificate-validated --region us-east-1 --certificate-arn "$CERT"
echo "Certificado emitido: $CERT"

log "3. Control de acceso de origen (OAC)"
OAC=$(aws cloudfront list-origin-access-controls \
  --query "OriginAccessControlList.Items[?Name=='$BUCKET'].Id | [0]" --output text)
if [[ "$OAC" == "None" ]]; then
  OAC=$(aws cloudfront create-origin-access-control --origin-access-control-config \
    "Name=$BUCKET,Description=Web comercial,SigningProtocol=sigv4,SigningBehavior=always,OriginAccessControlOriginType=s3" \
    --query OriginAccessControl.Id --output text)
fi

log "4. CloudFront Function: www → $DOMINIO"
FUNC=masquecitas-www
cat > $TRABAJO/func-www.js <<EOF
function handler(event) {
  var req = event.request;
  if (req.headers.host && req.headers.host.value === '$WWW') {
    return { statusCode: 301, statusDescription: 'Moved Permanently',
      headers: { location: { value: 'https://$DOMINIO' + req.uri } } };
  }
  return req;
}
EOF
if ! aws cloudfront describe-function --name "$FUNC" >/dev/null 2>&1; then
  aws cloudfront create-function --name "$FUNC" --function-code fileb://$TRABAJO/func-www.js \
    --function-config 'Comment=Redirige www al dominio,Runtime=cloudfront-js-2.0' >/dev/null
fi
ETAG=$(aws cloudfront describe-function --name "$FUNC" --query ETag --output text)
aws cloudfront publish-function --name "$FUNC" --if-match "$ETAG" >/dev/null 2>&1 || true
FUNC_ARN=$(aws cloudfront describe-function --name "$FUNC" --stage LIVE \
  --query FunctionSummary.FunctionMetadata.FunctionARN --output text)

log "5. Distribución de CloudFront"
DIST=$(aws cloudfront list-distributions \
  --query "DistributionList.Items[?contains(Aliases.Items || \`[]\`, '$DOMINIO')].Id | [0]" --output text)
if [[ "$DIST" == "None" ]]; then
  cat > $TRABAJO/distribucion.json <<EOF
{
  "CallerReference": "masquecitas-web-$(date +%s)",
  "Comment": "Web comercial masquecitas.com (1an3cktg9w0)",
  "Enabled": true,
  "Aliases": { "Quantity": 2, "Items": ["$DOMINIO", "$WWW"] },
  "DefaultRootObject": "index.html",
  "Origins": { "Quantity": 1, "Items": [{
    "Id": "s3-$BUCKET",
    "DomainName": "$BUCKET.s3.$REGION.amazonaws.com",
    "OriginAccessControlId": "$OAC",
    "S3OriginConfig": { "OriginAccessIdentity": "" }
  }]},
  "DefaultCacheBehavior": {
    "TargetOriginId": "s3-$BUCKET",
    "ViewerProtocolPolicy": "redirect-to-https",
    "AllowedMethods": { "Quantity": 2, "Items": ["GET", "HEAD"] },
    "Compress": true,
    "CachePolicyId": "$CACHE_OPTIMIZADA",
    "ResponseHeadersPolicyId": "$CABECERAS_SEGURIDAD",
    "FunctionAssociations": { "Quantity": 1, "Items": [
      { "FunctionARN": "$FUNC_ARN", "EventType": "viewer-request" } ] }
  },
  "CustomErrorResponses": { "Quantity": 2, "Items": [
    { "ErrorCode": 403, "ResponsePagePath": "/404.html", "ResponseCode": "404", "ErrorCachingMinTTL": 300 },
    { "ErrorCode": 404, "ResponsePagePath": "/404.html", "ResponseCode": "404", "ErrorCachingMinTTL": 300 } ]},
  "ViewerCertificate": {
    "ACMCertificateArn": "$CERT",
    "SSLSupportMethod": "sni-only",
    "MinimumProtocolVersion": "TLSv1.2_2021"
  },
  "PriceClass": "PriceClass_100",
  "HttpVersion": "http2and3",
  "IsIPV6Enabled": true
}
EOF
  DIST=$(aws cloudfront create-distribution --distribution-config file://$TRABAJO/distribucion.json \
    --query Distribution.Id --output text)
fi
DIST_DOMINIO=$(aws cloudfront get-distribution --id "$DIST" --query Distribution.DomainName --output text)
DIST_ARN=$(aws cloudfront get-distribution --id "$DIST" --query Distribution.ARN --output text)
echo "Distribución: $DIST ($DIST_DOMINIO)"

log "6. Política del bucket: solo esta distribución puede leer"
aws s3api put-bucket-policy --bucket "$BUCKET" --policy "$(cat <<EOF
{ "Version": "2012-10-17", "Statement": [{
    "Sid": "SoloCloudFront", "Effect": "Allow",
    "Principal": { "Service": "cloudfront.amazonaws.com" },
    "Action": "s3:GetObject", "Resource": "arn:aws:s3:::$BUCKET/*",
    "Condition": { "StringEquals": { "AWS:SourceArn": "$DIST_ARN" } } }] }
EOF
)"

log "7. Registros A y AAAA (alias) en Route 53"
python3 - "$DOMINIO" "$WWW" "$DIST_DOMINIO" "$ZONA_CLOUDFRONT" > $TRABAJO/alias.json <<'EOF'
import json,sys
dominio,www,destino,zona=sys.argv[1:]
print(json.dumps({"Changes":[{"Action":"UPSERT","ResourceRecordSet":{"Name":n,"Type":t,
  "AliasTarget":{"HostedZoneId":zona,"DNSName":destino,"EvaluateTargetHealth":False}}}
  for n in (dominio,www) for t in ("A","AAAA")]}))
EOF
aws route53 change-resource-record-sets --hosted-zone-id "$ZONA" \
  --change-batch file://$TRABAJO/alias.json --query ChangeInfo.Status --output text

log "Hecho. Distribución $DIST; publica la web con web-comercial/desplegar.sh"
echo "CloudFront tarda unos minutos en desplegarse: aws cloudfront wait distribution-deployed --id $DIST"
