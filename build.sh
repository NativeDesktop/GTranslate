#!/usr/bin/env bash
set -eu

cd "$(dirname "$0")"
npm install
npm run build:desktop -- "$@"
