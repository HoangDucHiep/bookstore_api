#!/usr/bin/env bash
# Chạy trên EC2 (do GitHub Actions gọi qua SSH, hoặc chạy tay): kéo image theo tag rồi khởi động lại api.
# Dùng: bash scripts/deploy-ec2.sh <tag>   (tag là SHA commit; bỏ trống = latest)
# Quay lại bản cũ: bash scripts/deploy-ec2.sh <sha-cũ>
set -euo pipefail

cd "$(dirname "$0")/.."
git pull --ff-only

set -a
. ./.env.prod
set +a

export IMAGE_TAG="${1:-latest}"
docker compose -f docker-compose.prod.yml pull api
docker compose -f docker-compose.prod.yml up -d --no-build
docker image prune -f
echo "Đã deploy image tag $IMAGE_TAG"
