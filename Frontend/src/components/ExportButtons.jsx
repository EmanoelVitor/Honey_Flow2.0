import React, { useState } from 'react';
import { FileText, FileSpreadsheet, Loader2 } from 'lucide-react';
import { baixarRelatorio } from '../services/reportService';
import '../assets/css/ExportButtons.css';

/**
 * Botões "PDF" e "CSV" que pedem o relatório ao Report Service.
 * Ficam dentro do .action-buttons-container, ao lado do "Voltar".
 */
const ExportButtons = ({ tipo, apiarioId, ano, onError, onSuccess }) => {
    const [gerando, setGerando] = useState(null); // 'pdf' | 'csv' | null

    const exportar = async (formato) => {
        if (gerando) return;
        setGerando(formato);
        try {
            await baixarRelatorio({ tipo, apiarioId, ano, formato });
            onSuccess?.(`Relatório ${formato.toUpperCase()} gerado.`);
        } catch (error) {
            console.error('[Report] Falha ao exportar:', error);
            onError?.(error.message || 'Não foi possível gerar o relatório.');
        } finally {
            setGerando(null);
        }
    };

    const desabilitado = !apiarioId || gerando !== null;

    return (
        <>
            <button
                className="btn-action btn-export-action"
                onClick={() => exportar('pdf')}
                disabled={desabilitado}
                title="Exportar relatório em PDF"
            >
                {gerando === 'pdf' ? <Loader2 size={18} className="spin" /> : <FileText size={18} />}
                PDF
            </button>
            <button
                className="btn-action btn-export-action"
                onClick={() => exportar('csv')}
                disabled={desabilitado}
                title="Exportar planilha CSV"
            >
                {gerando === 'csv' ? <Loader2 size={18} className="spin" /> : <FileSpreadsheet size={18} />}
                CSV
            </button>
        </>
    );
};

export default ExportButtons;
