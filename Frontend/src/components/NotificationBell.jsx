import React, { useEffect, useRef, useState } from 'react';
import { Bell, CheckCheck, Trash2 } from 'lucide-react';
import { useNotifications } from '../context/NotificationContext';
import '../assets/css/NotificationBell.css';

const formatTime = (iso) => {
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return '';
    return d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
};

const NotificationBell = () => {
    const { notifications, unreadCount, status, markAllAsRead, clearAll } = useNotifications();
    const [open, setOpen] = useState(false);
    const wrapperRef = useRef(null);

    // Fecha ao clicar fora
    useEffect(() => {
        if (!open) return;
        const onClick = (e) => {
            if (wrapperRef.current && !wrapperRef.current.contains(e.target)) setOpen(false);
        };
        document.addEventListener('mousedown', onClick);
        return () => document.removeEventListener('mousedown', onClick);
    }, [open]);

    const toggle = () => {
        if (open) markAllAsRead();
        setOpen((v) => !v);
    };

    return (
        <div className="notif-wrapper" ref={wrapperRef}>
            <button
                className="navbar-action-btn notif-btn"
                onClick={toggle}
                aria-label="Notificações"
                title={status === 'connected' ? 'Notificações em tempo real' : 'Reconectando...'}
            >
                <Bell size={20} />
                {unreadCount > 0 && (
                    <span className="notif-badge">{unreadCount > 9 ? '9+' : unreadCount}</span>
                )}
                <span className={`notif-status notif-status-${status}`} />
            </button>

            {open && (
                <div className="notif-dropdown" role="dialog" aria-label="Lista de notificações">
                    <div className="notif-header">
                        <span>Notificações</span>
                        <div className="notif-header-actions">
                            <button onClick={markAllAsRead} title="Marcar todas como lidas">
                                <CheckCheck size={16} />
                            </button>
                            <button onClick={clearAll} title="Limpar">
                                <Trash2 size={16} />
                            </button>
                        </div>
                    </div>

                    {notifications.length === 0 ? (
                        <p className="notif-empty">Nenhuma notificação por enquanto.</p>
                    ) : (
                        <ul className="notif-list">
                            {notifications.map((n) => (
                                <li key={n.id} className={`notif-item notif-${n.type} ${n.read ? '' : 'notif-unread'}`}>
                                    <div className="notif-item-top">
                                        <strong>{n.title}</strong>
                                        <time>{formatTime(n.occurredAt)}</time>
                                    </div>
                                    <p>{n.message}</p>
                                </li>
                            ))}
                        </ul>
                    )}
                </div>
            )}
        </div>
    );
};

export default NotificationBell;
