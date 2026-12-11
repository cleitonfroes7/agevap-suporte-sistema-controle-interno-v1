#!/bin/sh
set -eu

APP_USER="${MYSQL_APP_USER:-}"
APP_PASSWORD="${MYSQL_APP_PASSWORD:-}"
APP_DATABASE="${MYSQL_DATABASE:-app5p}"

if [ -z "$APP_USER" ] || [ -z "$APP_PASSWORD" ]; then
  echo "MYSQL_APP_USER/MYSQL_APP_PASSWORD nao informados; usuario dedicado da aplicacao nao sera criado."
  exit 0
fi

case "$APP_USER:$APP_DATABASE" in
  *[!a-zA-Z0-9_:]*) echo "Nome de usuario ou banco invalido." >&2; exit 1 ;;
esac
ESCAPED_PASSWORD=$(printf '%s' "$APP_PASSWORD" | sed "s/'/''/g")
export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"
mysql --protocol=socket -uroot --init-command="SET SESSION sql_mode='NO_BACKSLASH_ESCAPES'" <<SQL
CREATE USER IF NOT EXISTS '${APP_USER}'@'%' IDENTIFIED BY '${ESCAPED_PASSWORD}';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, REFERENCES ON \`${APP_DATABASE}\`.* TO '${APP_USER}'@'%';
FLUSH PRIVILEGES;
SQL

echo "Usuario dedicado da aplicacao '${APP_USER}' configurado com permissoes no banco '${APP_DATABASE}'."
