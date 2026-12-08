import React, { useState, useEffect, useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import { ArrowLeft, RefreshCw } from 'lucide-react';
import '../assets/css/HiveRegistration.css';
import '../assets/css/AuditLogs.css';
import Navbar from '../components/Navbar';
import ToastCenter from '../components/Toast';
import { isAdmin } from '../services/api';
import { buscarAuditoria } from '../services/auditService';

const PAGE_SIZE = 15;

const TIPOS = [
    { value: '', label: 'Todos' },
    { value: 'user', label: 'Usuário (todos)' },
    { value: 'user.created', label: 'Usuário criado' },
    { value: 'user.password_reset_requested', label: 'Recuperação de senha' },
    { value: 'venda.registrada', label: 'Venda registrada' },
    { value: 'apiario.criado', label: 'Apiário criado' },
];

const rotuloTipo = (tipo) => TIPOS.find((t) => t.value === tipo)?.label || tipo;

const resumo = (item) => {
    const p = item.payload || {};
    if (p.nome && p.email) return `${p.nome} (${p.email})`;
    if (p.email) return p.email;
    if (p.quantidade != null) return `${p.quantidade} kg`;
    return '-';
};

const AuditLogs = () => {
    const navigate = useNavigate();

    const [draft, setDraft] = useState({ userId: '', tipo: '', de: '', ate: '' });
    const [filtros, setFiltros] = useState({ userId: '', tipo: '', de: '', ate: '' });
    const [page, setPage] = useState(1);
    const [dados, setDados] = useState({ total: 0, itens: [] });
    const [loading, setLoading] = useState(false);
    const [auto, setAuto] = useState(false);
    const [toast, setToast] = useState(null);

    // Só administradores
    useEffect(() => {
        if (!isAdmin()) navigate('/dashboard');
    }, [navigate]);

    const carregar = useCallback(async (silencioso = false) => {
        if (!silencioso) setLoading(true);
        try {
            const res = await buscarAuditoria({ ...filtros, page, pageSize: PAGE_SIZE });
            setDados({ total: res.total, itens: res.itens });
        } catch (error) {
            setToast({ message: error.message || 'Erro ao carregar a auditoria.', type: 'error' });
        } finally {
            if (!silencioso) setLoading(false);
        }
    }, [filtros, page]);

    useEffect(() => {
        carregar();
    }, [carregar]);

    // Atualização automática (útil na demo: o evento aparece sozinho)
    useEffect(() => {
        if (!auto) return undefined;
        const id = setInterval(() => carregar(true), 5000);
        return () => clearInterval(id);
    }, [auto, carregar]);

    const aplicar = (e) => {
        e.preventDefault();
        setPage(1);
        setFiltros(draft);
    };

    const limpar = () => {
        const vazio = { userId: '', tipo: '', de: '', ate: '' };
        setDraft(vazio);
        setFiltros(vazio);
        setPage(1);
    };

    const totalPaginas = Math.max(1, Math.ceil(dados.total / PAGE_SIZE));

    return (
        <div className="registration-page">
            <Navbar />

            <main className="reg-content">
                <div className="reg-header-bar">
                    <div className="title-box">
                        <h1>Auditoria</h1>
                        <p className="subtitle">Histórico de eventos do sistema: quem fez o quê e quando</p>
                    </div>
                    <div className="action-buttons-container">
                        <button className="btn-action btn-cancel-action" onClick={() => navigate('/dashboard')}>
                            <ArrowLeft size={18} />
                            Voltar
                        </button>
                    </div>
                </div>

                <form className="audit-filters" onSubmit={aplicar}>
                    <div className="audit-field">
                        <label>Usuário (ID)</label>
                        <input
                            type="number"
                            min="1"
                            value={draft.userId}
                            onChange={(e) => setDraft({ ...draft, userId: e.target.value })}
                            placeholder="Todos"
                        />
                    </div>
                    <div className="audit-field">
                        <label>Tipo de evento</label>
                        <select value={draft.tipo} onChange={(e) => setDraft({ ...draft, tipo: e.target.value })}>
                            {TIPOS.map((t) => (
                                <option key={t.value} value={t.value}>{t.label}</option>
                            ))}
                        </select>
                    </div>
                    <div className="audit-field">
                        <label>De</label>
                        <input type="date" value={draft.de} onChange={(e) => setDraft({ ...draft, de: e.target.value })} />
                    </div>
                    <div className="audit-field">
                        <label>Até</label>
                        <input type="date" value={draft.ate} onChange={(e) => setDraft({ ...draft, ate: e.target.value })} />
                    </div>
                    <div className="audit-actions">
                        <button type="submit" className="audit-btn audit-btn-primary">Filtrar</button>
                        <button type="button" className="audit-btn" onClick={limpar}>Limpar</button>
                    </div>
                </form>

                <div className="audit-toolbar">
                    <span>{dados.total} registro(s)</span>
                    <div className="audit-toolbar-right">
                        <label className="audit-auto">
                            <input type="checkbox" checked={auto} onChange={(e) => setAuto(e.target.checked)} />
                            Atualizar automaticamente
                        </label>
                        <button type="button" className="audit-btn" onClick={() => carregar()}>
                            <RefreshCw size={14} /> Atualizar
                        </button>
                    </div>
                </div>

                <div className="audit-table-wrapper">
                    <table className="audit-table">
                        <thead>
                            <tr>
                                <th>Data e hora</th>
                                <th>Evento</th>
                                <th>Usuário</th>
                                <th>Resumo</th>
                                <th>Detalhes</th>
                            </tr>
                        </thead>
                        <tbody>
                            {loading && dados.itens.length === 0 ? (
                                <tr><td colSpan="5" className="audit-empty">Carregando...</td></tr>
                            ) : dados.itens.length === 0 ? (
                                <tr><td colSpan="5" className="audit-empty">Nenhum registro encontrado.</td></tr>
                            ) : (
                                dados.itens.map((item) => (
                                    <tr key={item.id}>
                                        <td>{new Date(item.ocorridoEm).toLocaleString('pt-BR')}</td>
                                        <td><span className="audit-badge">{rotuloTipo(item.tipo)}</span></td>
                                        <td>{item.userId ?? '-'}</td>
                                        <td>{resumo(item)}</td>
                                        <td>
                                            <details>
                                                <summary>Ver</summary>
                                                <pre>{JSON.stringify(item.payload, null, 2)}</pre>
                                            </details>
                                        </td>
                                    </tr>
                                ))
                            )}
                        </tbody>
                    </table>
                </div>

                <div className="audit-pagination">
                    <button className="audit-btn" disabled={page <= 1} onClick={() => setPage(page - 1)}>Anterior</button>
                    <span>Página {page} de {totalPaginas}</span>
                    <button className="audit-btn" disabled={page >= totalPaginas} onClick={() => setPage(page + 1)}>Próxima</button>
                </div>
            </main>

            {toast && (
                <ToastCenter message={toast.message} type={toast.type} onClose={() => setToast(null)} />
            )}
        </div>
    );
};

export default AuditLogs;
