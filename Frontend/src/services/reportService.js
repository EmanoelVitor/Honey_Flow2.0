// Report Service: gera relatórios em PDF/CSV.
// Por padrão a chamada passa pelo API Gateway (mesmo VITE_API_URL das outras rotas).
// VITE_REPORT_URL serve para testar o serviço direto, sem gateway (ex.: http://localhost:8083).
const REPORT_BASE_URL =
    import.meta.env.VITE_REPORT_URL || import.meta.env.VITE_API_URL || 'http://localhost:8080';

/**
 * Baixa um relatório gerado pelo Report Service.
 * @param {{ tipo: 'vendas'|'perdas'|'producao'|'doacoes'|'movimentacoes', apiarioId?: string|number, ano?: string|number, formato?: 'pdf'|'csv' }} opts
 */
export const baixarRelatorio = async ({ tipo, apiarioId, ano, formato = 'pdf' }) => {
    const token = localStorage.getItem('Token');

    const params = new URLSearchParams({ formato });
    if (apiarioId) params.set('apiarioId', apiarioId);
    if (ano) params.set('ano', ano);

    const url = `${REPORT_BASE_URL}/api/relatorios/${tipo}?${params.toString()}`;
    console.log('%c[Report] GET', 'color: #3b82f6; font-weight: bold;', url);

    const response = await fetch(url, {
        headers: token ? { Authorization: `Bearer ${token}` } : {},
    });

    if (response.status === 401) {
        throw new Error('Sessão expirada. Faça login novamente.');
    }
    if (!response.ok) {
        // O serviço responde ProblemDetails ({ detail }) ou { erro }
        let mensagem = `Erro ${response.status} ao gerar o relatório.`;
        try {
            const body = await response.json();
            mensagem = body?.detail || body?.erro || mensagem;
        } catch { /* corpo não era JSON */ }
        throw new Error(mensagem);
    }

    const blob = await response.blob();
    const nomeArquivo = `relatorio-${tipo}-${ano || 'periodo'}.${formato}`;

    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = nomeArquivo;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
};
