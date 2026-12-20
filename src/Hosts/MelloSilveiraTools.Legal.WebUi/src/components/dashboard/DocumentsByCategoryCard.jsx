import React from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { FolderOpen } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { PieChart, Pie, Cell, ResponsiveContainer, Tooltip } from 'recharts';

const CHART_COLORS = ['hsl(222, 47%, 18%)', 'hsl(42, 87%, 55%)', 'hsl(173, 58%, 39%)', 'hsl(12, 76%, 61%)', 'hsl(197, 37%, 24%)'];

const categoryLabels = {
  contrato: 'Contrato', procuração: 'Procuração', petição: 'Petição',
  parecer: 'Parecer', notificação: 'Notificação', certidão: 'Certidão',
  escritura: 'Escritura', acordo: 'Acordo', sentença: 'Sentença',
  recurso: 'Recurso', outro: 'Outro',
};

export default function DocumentsByCategoryCard({ documents = [] }) {
  const navigate = useNavigate();

  const data = Object.entries(
    documents.reduce((acc, doc) => {
      const key = categoryLabels[doc.category] || 'Outro';
      acc[key] = (acc[key] || 0) + 1;
      return acc;
    }, {})
  ).map(([name, value]) => ({ name, value })).sort((a, b) => b.value - a.value);

  return (
    <Card>
      <CardHeader className="pb-3">
        <div className="flex items-center justify-between">
          <CardTitle className="font-heading text-base flex items-center gap-2">
            <FolderOpen className="h-4 w-4 text-primary/70" /> Cofre por Categoria
          </CardTitle>
          <button onClick={() => navigate('/documents')} className="text-xs text-primary hover:underline">Abrir cofre</button>
        </div>
      </CardHeader>
      <CardContent>
        {data.length === 0 ? (
          <p className="text-sm text-muted-foreground text-center py-10">Nenhum documento no cofre</p>
        ) : (
          <>
            <div className="h-40">
              <ResponsiveContainer width="100%" height="100%">
                <PieChart>
                  <Pie data={data} cx="50%" cy="50%" innerRadius={42} outerRadius={68} paddingAngle={3} dataKey="value">
                    {data.map((_, i) => <Cell key={i} fill={CHART_COLORS[i % CHART_COLORS.length]} />)}
                  </Pie>
                  <Tooltip formatter={(value, name) => [value, name]} />
                </PieChart>
              </ResponsiveContainer>
            </div>
            <div className="space-y-1.5 mt-1">
              {data.slice(0, 5).map((item, i) => (
                <div key={item.name} className="flex items-center justify-between text-xs">
                  <div className="flex items-center gap-2 min-w-0">
                    <div className="h-2 w-2 rounded-full flex-shrink-0" style={{ background: CHART_COLORS[i % CHART_COLORS.length] }} />
                    <span className="text-muted-foreground truncate">{item.name}</span>
                  </div>
                  <span className="font-medium">{item.value}</span>
                </div>
              ))}
            </div>
          </>
        )}
      </CardContent>
    </Card>
  );
}
