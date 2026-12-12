#!/usr/bin/env bash
set -euo pipefail
: "${ConnectionStrings__SigaPostgres:?Falta la conexion PostgreSQL}"
: "${PORT:=10000}"
export ASPNETCORE_ENVIRONMENT=Production Siga__Render=true Siga__DemoPrivada=true
export Siga__ApiUrl=http://127.0.0.1:5188
export AllowedHosts="${RENDER_EXTERNAL_HOSTNAME:-localhost};localhost;127.0.0.1;[::1]"
raiz="${SIGA_APP_ROOT:-/app}"
api_pid=
web_pid=

cerrar() {
    if [[ -n "$web_pid" ]]; then kill "$web_pid" 2>/dev/null || true; fi
    if [[ -n "$api_pid" ]]; then kill "$api_pid" 2>/dev/null || true; fi
    wait || true
}
trap cerrar EXIT
trap 'exit 0' TERM INT

(cd "$raiz/api" && exec dotnet Siga.Api.dll --urls http://127.0.0.1:5188) &
api_pid=$!
lista=0
for ((i=0; i<90; i++)); do
    if curl --noproxy '*' -fsS --max-time 2 http://127.0.0.1:5188/healthz >/dev/null 2>&1; then
        lista=1
        break
    fi
    if ! kill -0 "$api_pid" 2>/dev/null; then break; fi
    sleep 1
done
if [[ "$lista" != 1 ]]; then echo "La API no pudo iniciar." >&2; exit 1; fi

(cd "$raiz/web" && unset Siga__Gemini__ApiKey && exec dotnet Siga.Web.dll --urls "http://0.0.0.0:$PORT") &
web_pid=$!
wait -n "$api_pid" "$web_pid"
# Si alguno finaliza, Render debe reiniciar la instancia completa.
exit 1
