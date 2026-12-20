import React from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Scale } from 'lucide-react';
import { useNavigate } from 'react-router-dom';

const AREA_COLORS = ['bg-primary', 'bg-amber-500', 'bg-emerald-500', 'bg-sky-500', 'bg-rose-500', 'bg-violet-500', 'bg-teal-500', 'bg-slate-400'];

export default function CasesByAreaCard({ cases = [] }) {
  const navigate = useNavigate();
  const total = cases.length;

  const byArea = Object.entries(
    cases.reduce((acc, item) => {
      const key = item.practice_area || 'Outro';
      acc[key] = (acc[key] || 0) + 1;
      return acc;
    }, {})
  ).sort((a, b) => b[1] - a[1]);

  return (
    <Card>
      <CardHeader className="pb-3">
        <div className="flex items-center justify-between">
          <CardTitle className="font-heading text-base flex items-center gap-2">
            <Scale className="h-4 w-4 text-primary/70" /> Casos por Área
          </CardTitle>
          <button onClick={() => navigate('/cases')} className="text-xs text-primary hover:underline">Ver todos</button>
        </div>
      </CardHeader>
      <CardContent>
        {total === 0 ? (
          <p className="text-sm text-muted-foreground text-center py-10">Nenhum caso cadastrado</p>
        ) : (
          <div className="space-y-3">
            {byArea.map(([area, count], index) => (
              <div key={area} className="space-y-1">
                <div className="flex items-center justify-between text-xs">
                  <span className="text-muted-foreground truncate">{area}</span>
                  <span className="font-medium">{count}</span>
                </div>
                <div className="h-2 rounded-full bg-muted overflow-hidden">
                  <div
                    className={`h-full rounded-full ${AREA_COLORS[index % AREA_COLORS.length]}`}
                    style={{ width: `${Math.round((count / total) * 100)}%` }}
                  />
                </div>
              </div>
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
