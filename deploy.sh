#!/bin/sh
set -e
cd "$(dirname "$0")/server/stack"
if [ ! -f .env ]; then
  echo "Create server/stack/.env from .env.example"
  exit 1
fi
if [ ! -f aec.json ]; then
  echo "Create server/stack/aec.json from aec.example.json"
  exit 1
fi
docker compose up -d --build
docker compose ps
