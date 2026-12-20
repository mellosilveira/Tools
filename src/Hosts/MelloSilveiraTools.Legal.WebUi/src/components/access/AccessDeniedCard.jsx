import React from 'react';
import { Lock } from 'lucide-react';

export default function AccessDeniedCard({ count, level }) {
  const colors = {
    confidencial: 'border-amber-200 bg-amber-50/50 text-amber-700',
    restrito: 'border-red-200 bg-red-50/50 text-red-700',
  };

  const colorClass = colors[level] || colors.confidencial;

  return (
    <div className={`rounded-xl border-2 border-dashed p-5 flex items-center gap-4 ${colorClass}`}>
      <div className="h-10 w-10 rounded-full bg-current/10 flex items-center justify-center flex-shrink-0">
        <Lock className="h-5 w-5" />
      </div>
      <div>
        <p className="font-semibold text-sm">
          {count} documento{count !== 1 ? 's' : ''} {level === 'restrito' ? 'restrito' : 'confidencial'}{count !== 1 ? 's' : ''}
        </p>
        <p className="text-xs opacity-70 mt-0.5">
          Você não tem permissão para visualizar {count !== 1 ? 'esses documentos' : 'esse documento'}.
          Solicite acesso ao administrador.
        </p>
      </div>
    </div>
  );
}
