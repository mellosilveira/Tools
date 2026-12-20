import React from 'react';
import { useNavigate } from 'react-router-dom';
import { ArrowLeft } from 'lucide-react';

export default function BackHeader({ title, backPath }) {
  const navigate = useNavigate();
  return (
    <div
      className="flex items-center gap-3 mb-4 select-none"
      style={{ paddingTop: 'env(safe-area-inset-top)' }}
    >
      <button
        onClick={() => (backPath ? navigate(backPath) : navigate(-1))}
        className="flex items-center justify-center h-9 w-9 rounded-lg hover:bg-accent transition-colors"
      >
        <ArrowLeft className="h-5 w-5" />
      </button>
      <h1 className="text-lg font-semibold truncate">{title}</h1>
    </div>
  );
}
