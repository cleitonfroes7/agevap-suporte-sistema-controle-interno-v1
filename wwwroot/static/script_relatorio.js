(() => {
    const content = document.getElementById('report-content');
    if (!content) return;
    const generate = document.getElementById('generate-report');
    const exportButton = document.getElementById('export-report');
    const printButton = document.getElementById('print-report');
    const status = document.getElementById('report-status');
    let controller, requestId = 0, loadedQuery = null, exporting = false;

    function query() {
        const period = document.getElementById('date-range').value;
        return new URLSearchParams({
            dias: period === 'todos' ? '30' : period, todoPeriodo: String(period === 'todos'),
            modalidade: document.getElementById('filter').value,
            tipo: document.getElementById('report-type').value,
            area: document.getElementById('report-area').value
        });
    }

    async function failure(response) {
        if (response.status === 401) return 'Sua sessão expirou. Entre novamente.';
        try { const body = await response.json(); return body.message || 'Não foi possível gerar o relatório.'; }
        catch { return 'Não foi possível gerar o relatório. Tente novamente.'; }
    }

    async function generateReport() {
        const current = ++requestId, parameters = query();
        controller?.abort(); controller = new AbortController();
        loadedQuery = null; exportButton.disabled = true; printButton.disabled = true; generate.disabled = true;
        content.setAttribute('aria-busy', 'true'); status.textContent = 'Gerando relatório…';
        try {
            const response = await fetch(`/api/relatorios/documento?${parameters}`, { cache: 'no-store', signal: controller.signal });
            if (!response.ok) throw new Error(await failure(response));
            const html = await response.text();
            if (current !== requestId) return;
            const document = new DOMParser().parseFromString(html, 'text/html');
            const report = document.querySelector('.ci-report');
            if (!report) throw new Error('O documento retornado não é um relatório válido.');
            content.replaceChildren(report);
            loadedQuery = parameters.toString();
            const sections = report.querySelectorAll('.ci-report__sheet').length;
            status.textContent = `Relatório atualizado · ${sections} seção(ões)`;
            exportButton.disabled = exporting; printButton.disabled = false;
        } catch (error) {
            if (error.name === 'AbortError' || current !== requestId) return;
            const message = document.createElement('p'); message.className = 'report-error';
            message.textContent = error.message || 'Não foi possível gerar o relatório.';
            content.replaceChildren(message); status.textContent = 'Falha na geração.';
        } finally {
            if (current === requestId) { generate.disabled = false; content.setAttribute('aria-busy', 'false'); }
        }
    }

    async function exportPDF() {
        if (!loadedQuery || exporting) return;
        const parameters = loadedQuery, current = requestId;
        exporting = true; exportButton.disabled = true; exportButton.textContent = 'Preparando PDF…';
        status.textContent = 'Gerando PDF com texto selecionável e tabelas paginadas…';
        try {
            const response = await fetch(`/api/relatorios/pdf?${parameters}`, { cache: 'no-store' });
            if (!response.ok) throw new Error(await failure(response));
            if (!(response.headers.get('content-type') || '').includes('application/pdf')) throw new Error('O servidor não retornou um PDF válido.');
            const blob = await response.blob(), url = URL.createObjectURL(blob);
            const link = document.createElement('a'); link.href = url;
            const filename = response.headers.get('content-disposition')?.match(/filename\*?=(?:UTF-8''|\")?([^\";]+)/i)?.[1];
            link.download = filename ? decodeURIComponent(filename) : 'controle-interno-relatorio.pdf';
            document.body.append(link); link.click(); link.remove();
            setTimeout(() => URL.revokeObjectURL(url), 30000);
            if (current === requestId) status.textContent = 'PDF gerado. Confira o arquivo nos downloads.';
        } catch (error) {
            if (current === requestId) status.textContent = error.message || 'Não foi possível baixar o PDF. Você também pode usar Imprimir.';
        } finally {
            exporting = false; exportButton.disabled = !loadedQuery; exportButton.textContent = 'Baixar PDF';
        }
    }

    document.getElementById('report-controls').addEventListener('submit', event => { event.preventDefault(); generateReport(); });
    for (const id of ['report-type', 'date-range', 'filter', 'report-area']) document.getElementById(id).addEventListener('change', generateReport);
    exportButton.addEventListener('click', exportPDF);
    printButton.addEventListener('click', async () => {
        if (!loadedQuery) return;
        await Promise.all([...content.querySelectorAll('img')].map(img => img.decode().catch(() => {})));
        window.print();
    });
    generateReport();
})();
