import React from 'react';
import { useNavigate } from 'react-router-dom';
import { Trophy, ChevronRight } from 'lucide-react';

export default function ShowDoMilhaoCard() {
  const navigate = useNavigate();

  return (
    <div
      onClick={() => navigate('/training/session')}
      className="group relative overflow-hidden cursor-pointer rounded-2xl bg-gradient-to-br from-amber-500 via-amber-600 to-amber-700 p-6 text-white shadow-lg shadow-amber-500/30 transition-all hover:shadow-xl hover:shadow-amber-500/40 hover:-translate-y-0.5"
    >
      <div className="relative z-10 flex items-center gap-5">
        <div className="h-16 w-16 rounded-full bg-white/20 backdrop-blur flex items-center justify-center flex-shrink-0">
          <Trophy className="h-8 w-8 text-white" />
        </div>
        <div className="flex-1 min-w-0">
          <h2 className="font-heading text-xl font-bold">Show do Milhão</h2>
          <p className="text-sm text-amber-50/90 mt-0.5">
            Escolha os temas e a quantidade de questões. Responda, use ajudas e ganhe prêmios!
          </p>
        </div>
        <ChevronRight className="h-6 w-6 text-white/70 group-hover:translate-x-1 transition-transform flex-shrink-0" />
      </div>
      <div className="absolute -right-8 -bottom-8 h-32 w-32 rounded-full bg-white/10" />
      <div className="absolute right-12 -top-4 h-16 w-16 rounded-full bg-white/5" />
    </div>
  );
}
