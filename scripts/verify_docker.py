"""Run HTTP/MySQL regression checks in a disposable database and web container.

Uses the newly built local image. Business records and existing user accounts are untouched.
"""
import datetime
import hashlib
import http.cookiejar
import json
from pathlib import Path
import secrets
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request


def docker(*args, data=None):
    result = subprocess.run(["docker", *args], input=data, capture_output=True)
    if result.returncode:
        raise RuntimeError("Falha no comando Docker da validação isolada.")
    return result.stdout


def main():
    info = json.loads(docker("inspect", "app_ci_v3_db"))[0]
    if Path(info["Config"]["Labels"]["com.docker.compose.project.working_dir"]).resolve() != Path(__file__).resolve().parent.parent:
        raise RuntimeError("Contêiner de outra pasta.")
    network = next(iter(info["NetworkSettings"]["Networks"]))
    database_host = info["Name"].lstrip("/")
    suffix = secrets.token_hex(5)
    database = "ci_validation_" + suffix
    user = "ci_test_" + suffix
    container = "ci-validation-" + suffix
    password = secrets.token_hex(24)
    preview = "--preview" in sys.argv
    login_password = "CiPreviewOnly2026!" if preview else secrets.token_hex(16)
    temp_env = None
    db_created = False
    container_started = False

    def sql(command):
        return docker("exec", "-i", "app_ci_v3_db", "sh", "-c",
                      'export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"; exec mysql -uroot --default-character-set=utf8mb4 --batch --skip-column-names',
                      data=command.encode("utf-8")).decode("utf-8")

    try:
        sql(f"CREATE DATABASE `{database}` CHARACTER SET utf8mb4; CREATE USER '{user}'@'%' IDENTIFIED BY '{password}'; "
            f"GRANT SELECT,INSERT,UPDATE,DELETE,CREATE,ALTER,INDEX,REFERENCES ON `{database}`.* TO '{user}'@'%';")
        db_created = True
        with tempfile.NamedTemporaryFile(mode="w", suffix=".env", encoding="utf-8", delete=False) as handle:
            temp_env = Path(handle.name)
            handle.write(f"ConnectionStrings__DefaultConnection=Server={database_host};Port=3306;Database={database};User Id={user};Password={password};\n"
                         "ASPNETCORE_ENVIRONMENT=Production\nTZ=America/Sao_Paulo\nDataProtection__KeysPath=/tmp/ci-validation-keys\n")
        docker("run", "--detach", "--name", container, "--network", network,
               "--publish", "127.0.0.1::5014", "--env-file", str(temp_env), "app-controle-interno-main-web")
        container_started = True
        port = json.loads(docker("inspect", container))[0]["NetworkSettings"]["Ports"]["5014/tcp"][0]["HostPort"]
        base = "http://127.0.0.1:" + port
        jar = http.cookiejar.CookieJar()
        opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))

        def request(path, payload=None, method="GET", expected=200, form=False):
            headers = {"Accept": "application/json"}
            if payload is not None:
                body = urllib.parse.urlencode(payload).encode() if form else json.dumps(payload).encode()
                headers["Content-Type"] = "application/x-www-form-urlencoded" if form else "application/json"
            else:
                body = None
            token = next((urllib.parse.unquote(cookie.value) for cookie in jar if cookie.name == "XSRF-TOKEN"), None)
            if token and method not in ("GET", "HEAD"):
                headers["X-CSRF-TOKEN"] = token
            req = urllib.request.Request(base + path, body, headers, method=method)
            try:
                response = opener.open(req, timeout=12)
            except urllib.error.HTTPError as error:
                response = error
            result = response.read()
            if response.code != expected:
                raise AssertionError(f"{method} {path}: esperado {expected}, recebido {response.code}: {result[:300].decode(errors='replace')}")
            return json.loads(result) if response.headers.get_content_type() == "application/json" else result.decode()

        for attempt in range(45):
            try:
                request("/health")
                break
            except (urllib.error.URLError, AssertionError, OSError):
                if attempt == 44:
                    raise RuntimeError("A imagem não iniciou na base isolada.")
                time.sleep(1)

        salt = secrets.token_hex(8)
        digest = hashlib.pbkdf2_hmac("sha256", login_password.encode(), salt.encode(), 260000).hex()
        sql(f"INSERT INTO `{database}`.usuario (name,login,email,senha,perfil,empresa,ativo) VALUES "
            f"('Validação isolada','ci-validation','validation@example.invalid','pbkdf2:sha256:260000${salt}${digest}','USER_ADM','AGEVAP',1);")
        request("/api/relatorios", expected=401)
        request("/api/dashboard/executivo", expected=401)
        request("/login")
        request("/login", {"email": "ci-validation", "password": login_password}, "POST", form=True)
        page = request("/TELA-RELATORIO")
        assert "script_relatorio.js?v=" in page and "generateGeneralReport(30" not in page
        executive_page = request("/DASHBOARD-EXECUTIVO")
        for marker in ['tab-sankey', 'tab-chord', 'tab-funnel', '/DASHBOARD-CONF', '/DASHBOARD-CRONO', 'theme_workspace.css?v=', 'script_executivo.js?v=']:
            assert marker in executive_page, f"Elemento ausente na página executiva: {marker}"
        assert request("/api/dashboard/executivo")["resumo"]["taxaConformidade"] is None
        request("/api/relatorios?dias=0", expected=400)
        assert request("/api/relatorios?dias=30")["resumo"]["checklists"] == 0
        print("OK: inicialização MySQL, autenticação, CSRF e relatório sem dados.")

        if preview:
            # Copy only the business tables into the disposable schema. Real accounts are not copied.
            snapshot = docker("exec", "app_ci_v3_db", "sh", "-c",
                'export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"; exec mysqldump -uroot --single-transaction '
                '--no-create-info --complete-insert --skip-triggers --no-tablespaces --set-gtid-purged=OFF '
                '"$MYSQL_DATABASE" processo checklist elemento item crono_analise')
            sql(f"USE `{database}`;\n" + snapshot.decode("utf-8"))
            print(f"PREVIEW_URL={base}/DASHBOARD-EXECUTIVO", flush=True)
            print("PREVIEW_LOGIN=ci-validation; conta temporária isolada, senha de teste definida no script.", flush=True)
            print("Envie Enter nesta sessão quando terminar a conferência visual.", flush=True)
            sys.stdin.readline()
            return

        today = datetime.date.today().isoformat()
        area = request("/api/processos/areas")["areas"][0]
        process = request("/api/salvar-processo", {"numero": "99999.999999/2026", "objeto": "Validação isolada", "modalidade": "dispensa",
            "data_abertura": today, "competencia": "Teste", "area": area}, "POST", expected=201)
        process_id = process.get("id") or process.get("processo_id") or process.get("processo", {}).get("id")
        assert process_id, "Processo de teste não retornou ID"
        created = request("/novo-checklist", {"processo_id": process_id, "modalidade": "dispensa", "tipo": "pedido-cot-dispensa-p1",
            "data_criacao": today, "competencias": "Teste", "status": "em_preenchimento",
            "perguntas": [{"titulo": "Documento", "date": today, "nup": "TEST-1", "subPerguntas": [{"pergunta": "Documento válido?", "resposta": "conforme"}]}],
            "marcos": [{"nome": "Análise", "data_inicio": today, "data_fim": today, "tempo_dias": 0}]}, "POST")
        checklist_id = created["checklist_id"]
        request(f"/api/editar-checklist/{checklist_id}", {"status": "concluido", "competencia": "Atualizada"}, "PUT")
        report = request("/api/relatorios?dias=30")
        assert report["resumo"]["checklists"] == 1 and report["resumo"]["concluidos"] == 1
        assert report["resumo"]["taxaConformidade"] == 100
        assert sql(f"SELECT competencia FROM `{database}`.checklist WHERE id={checklist_id};").strip() == "Atualizada"
        print("OK: criação, edição JSON, conclusão e números reais do relatório no MySQL.")

        gestor = request("/novo-checklist", {"processo_id": process_id, "modalidade": "dispensa", "tipo": "gestor-unico",
            "data_criacao": today, "competencias": "Teste", "status": "em_preenchimento",
            "perguntas": [{"titulo": "Gestor", "date": today, "nup": "TEST-2", "subPerguntas": [{"pergunta": "Gestor designado?", "resposta": "conforme"}]}],
            "marcos": []}, "POST")
        request(f"/api/editar-checklist/{gestor['checklist_id']}", {"status": "concluido"}, "PUT")
        assert request("/api/relatorios?dias=30")["resumo"]["concluidos"] == 2
        print("OK: modelo Gestor conclui sem exigir marcos que não existem no formulário.")
        executive = request("/api/dashboard/executivo")
        assert executive["resumo"]["checklists"] == 2
        assert executive["resumo"]["processos"] == 1
        assert executive["resumo"]["itensAvaliados"] == 2
        assert executive["resumo"]["taxaConformidade"] == 100
        assert len(executive["registros"]) == 2
        assert request("/api/dashboard/executivo?area=inexistente")["resumo"]["checklists"] == 0
        assert request("/api/dashboard/executivo?modalidade=Dispensa")["resumo"]["checklists"] == 2
        request("/api/dashboard/executivo?inicio=2026-12-10&fim=2026-12-01", expected=400)
        print("OK: Dashboard Executivo, três visualizações, filtros e contagens no mesmo recorte.")

        employee = {"unidadeId": "teste", "unidadeNome": "Unidade de teste", "nome": "Anterior", "cargo": "Analista", "telefone": "123", "email": "validation@example.invalid", "local": "Sede"}
        employee_id = request("/api/organograma/funcionarios", employee, "POST")["id"]
        employee["nome"] = "Atualizado"
        request(f"/api/organograma/funcionarios/{employee_id}", employee, "PUT")
        assert sql(f"SELECT nome FROM `{database}`.organograma_funcionario WHERE id={employee_id};").strip() == "Atualizado"
        sql(f"UPDATE `{database}`.usuario SET ativo=0;")
        request("/api/relatorios", expected=401)
        print("OK: edição do organograma persistida e sessão revogada após desativação.")
    finally:
        if container_started:
            docker("rm", "--force", container)
        if db_created:
            sql(f"DROP DATABASE `{database}`; DROP USER IF EXISTS '{user}'@'%';")
        if temp_env is not None:
            temp_env.unlink(missing_ok=True)
        print("Ambiente de validação removido; dados reais preservados.")


if __name__ == "__main__":
    main()
