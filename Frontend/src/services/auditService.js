// Audit Service: por padrão via API Gateway (rota /api/auditoria). VITE_AUDIT_URL acessa o serviço direto (8082).
const AUDIT_BASE_URL =
    import.meta.env.VITE_AUDIT_URL || import.meta.env.VITE_API_URL || 'http://localhost:8080';

export const buscarAuditoria = async ({ userId, tipo, de, ate, page = 1, pageSize = 15 } = {}) => {
    const token = localStorage.getItem('Token');

    const params = new URLSearchParams();
    if (userId) params.set('userId', userId);
    if (tipo) params.set('tipo', tipo);
    if (de) params.set('de', de);
    if (ate) params.set('ate', ate);
    params.set('page', page);
    params.set('pageSize', pageSize);

    const response = await fetch(`${AUDIT_BASE_URL}/api/auditoria?${params.toString()}`, {
        headers: { Authorization: `Bearer ${token}` },
    });

    if (response.status === 401 || response.status === 403) {
        const err = new Error('Acesso restrito a administradores.');
        err.status = response.status;
        throw err;
    }
    if (!response.ok) {
        throw new Error(`Erro ${response.status} ao consultar a auditoria.`);
    }
    return response.json();
};
