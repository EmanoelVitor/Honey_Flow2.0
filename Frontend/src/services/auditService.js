// O AuditService roda em outra porta (8082). Pode ser trocado com VITE_AUDIT_URL.
const AUDIT_BASE_URL = import.meta.env.VITE_AUDIT_URL || 'http://localhost:8082';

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
