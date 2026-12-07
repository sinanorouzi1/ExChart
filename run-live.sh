#!/bin/bash
set -u
ROOT=/workspace/chats/56434860b1b26938909b43cd
cd "$ROOT"

# --- postgres ---
rm -f "$ROOT/.devpg/data/postmaster.pid" "$ROOT/.devpg/sock/.s.PGSQL.55432" "$ROOT/.devpg/sock/.s.PGSQL.55432.lock"
LD_LIBRARY_PATH="$ROOT/.devpg/root/usr/lib/x86_64-linux-gnu" "$ROOT/.devpg/root/usr/lib/postgresql/16/bin/pg_ctl" \
  -D "$ROOT/.devpg/data" -o "-p 55432 -k $ROOT/.devpg/sock" -l "$ROOT/.devpg/postgres.log" start >/tmp/pg.out 2>&1
sleep 2

# --- cloudflared tunnel ---
: > "$ROOT/.cf.log"
/tmp/cloudflared tunnel --protocol http2 --url http://localhost:3000 > "$ROOT/.cf.log" 2>&1 &
CF_PID=$!
for i in $(seq 1 40); do
  CF_URL=$(grep -o "https://[a-z0-9-]*\.trycloudflare\.com" "$ROOT/.cf.log" | tail -1)
  [ -n "$CF_URL" ] && break
  sleep 2
done
CF_HOST="${CF_URL#https://}"
echo "TUNNEL_URL=$CF_URL"

# --- api ---
export DOTNET_ROOT=/workspace/homes/56434860b1b26938909b43cd/.dotnet
export PATH="$DOTNET_ROOT:$PATH"
export ConnectionStrings__Postgres='Host=127.0.0.1;Port=55432;Database=exchart;Username=postgres'
export Auth__SigningKey='change-me-at-least-32-characters-long-key'
export App__PublicUrl='http://localhost:3000'
dotnet run --project "$ROOT/src/ExChart.Api" --urls http://0.0.0.0:5099 > "$ROOT/.devapi.log" 2>&1 &
API_PID=$!

# --- web ---
cd "$ROOT/web"
export EXCHART_API_URL=http://127.0.0.1:5099
export NEXT_ALLOWED_DEV_ORIGIN="$CF_HOST,iux3ubaok3-3000.agent37.app"
npm run dev > "$ROOT/web/.devweb.log" 2>&1 &
WEB_PID=$!
cd "$ROOT"

# wait for readiness
sleep 30
echo "READY api=$(curl -s -o /dev/null -w %{http_code} http://127.0.0.1:5099/api/v1/health) web=$(curl -s -o /dev/null -w %{http_code} http://127.0.0.1:3000/) tunnel=$CF_URL"

# keep alive ~9 minutes
sleep 540

# cleanup
kill $WEB_PID $API_PID $CF_PID 2>/dev/null
wait 2>/dev/null
echo "SESSION_ENDED"