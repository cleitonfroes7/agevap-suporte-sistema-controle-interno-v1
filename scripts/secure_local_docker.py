"""Back up the existing local database and prepare dedicated Docker credentials.

Run from the repository root before `docker compose up -d --build`.
Secrets are written only to the ignored .env file; SQL dumps stay in Documents/Backups.
This script never removes or reinitializes the database volume.
"""
import datetime
import json
import os
from pathlib import Path
import re
import secrets
import subprocess


def docker(*args, data=None):
    result = subprocess.run(["docker", *args], input=data, capture_output=True)
    if result.returncode:
        raise RuntimeError("A operação Docker/MySQL falhou; nenhuma credencial será exibida.")
    return result.stdout


def main():
    workspace = Path(__file__).resolve().parent.parent
    info = json.loads(docker("inspect", "app_ci_v3_db"))[0]
    configured_dir = info["Config"]["Labels"]["com.docker.compose.project.working_dir"]
    if Path(configured_dir).resolve() != workspace:
        raise RuntimeError("O contêiner MySQL não pertence a esta pasta.")
    env = dict(entry.split("=", 1) for entry in info["Config"]["Env"] if "=" in entry)
    database = env.get("MYSQL_DATABASE", "app5p")
    if not re.fullmatch(r"[a-zA-Z0-9_]+", database):
        raise RuntimeError("Nome de banco inválido.")

    backup_dir = Path.home() / "Documents" / "Backups" / "app-controle-interno"
    backup_dir.mkdir(parents=True, exist_ok=True)
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    backup = backup_dir / f"app5p_before_security_{stamp}.sql"
    partial = backup.with_suffix(".sql.partial")
    with partial.open("wb") as target:
        result = subprocess.run([
            "docker", "exec", "app_ci_v3_db", "sh", "-c",
            'export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"; exec mysqldump -uroot '
            '--single-transaction --routines --events --triggers --no-tablespaces '
            '--set-gtid-purged=OFF --databases "$MYSQL_DATABASE"'
        ], stdout=target, stderr=subprocess.PIPE)
    if result.returncode or partial.stat().st_size < 100:
        raise RuntimeError("O backup falhou. Nenhuma senha foi alterada.")
    partial.replace(backup)
    print(f"Backup salvo: {backup}")

    def sql(command):
        return docker("exec", "-i", "app_ci_v3_db", "sh", "-c",
                      'export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"; exec mysql -uroot --batch --skip-column-names',
                      data=command.encode("utf-8")).decode("utf-8")

    root_password = env["MYSQL_ROOT_PASSWORD"]
    rotate_root = root_password == "admin"
    new_root_password = secrets.token_hex(32) if rotate_root else root_password
    app_user = "app_ci_user"
    app_password = secrets.token_hex(32)
    root_hosts = sql("SELECT Host FROM mysql.user WHERE User='root';").splitlines() if rotate_root else []

    env_path = workspace / ".env"
    old_text = env_path.read_text(encoding="utf-8-sig") if env_path.exists() else ""
    values = {
        "MYSQL_ROOT_PASSWORD": new_root_password,
        "MYSQL_DATABASE": database,
        "DB_HOST": "db", "DB_PORT": "3306", "DB_NAME": database,
        "DB_USER": app_user, "DB_PASSWORD": app_password,
    }
    lines = old_text.splitlines()
    for key, value in values.items():
        if any(char in value for char in '\r\n"'):
            raise RuntimeError("A credencial existente exige configuração manual de .env.")
        line = f'{key}="{value}"'
        indexes = [i for i, current in enumerate(lines) if re.match(rf"^\s*{key}\s*=", current)]
        if indexes:
            for index in indexes:
                lines[index] = line
        else:
            lines.append(line)
    pending_env = workspace / ".env.pending"
    pending_env.write_text("\n".join(lines) + "\n", encoding="utf-8")

    # Persist the new credentials before changing accounts so an interrupted run is recoverable.
    if env_path.exists():
        (backup_dir / f"environment_before_security_{stamp}.env").write_text(old_text, encoding="utf-8")
    pending_env.replace(env_path)
    statements = [
        f"CREATE USER IF NOT EXISTS '{app_user}'@'%' IDENTIFIED BY '{app_password}';",
        f"ALTER USER '{app_user}'@'%' IDENTIFIED BY '{app_password}';",
        f"GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, REFERENCES ON `{database}`.* TO '{app_user}'@'%';",
    ]
    if rotate_root:
        for host in root_hosts:
            escaped_host = host.replace("'", "''")
            statements.append(f"ALTER USER 'root'@'{escaped_host}' IDENTIFIED BY '{new_root_password}';")
    sql("\n".join(statements))
    print("Usuário dedicado configurado; credenciais salvas no .env ignorado pelo Git.")
    print(f"Senha root padrão substituída: {'sim' if rotate_root else 'não era a senha padrão'}.")
    print("Próximo passo: docker compose up -d --build (preserva o volume existente).")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(str(error))
        raise SystemExit(1)
