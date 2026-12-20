import React from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { FileText, Pencil, FileSignature, Plus, Layers } from 'lucide-react';
import { TEMPLATE_CATEGORIES } from '@/lib/minutas';

const categoryLabel = (value) => TEMPLATE_CATEGORIES.find((item) => item.value === value)?.label || 'Modelo';

export default function TemplateLibrary({ templates, isLoading, canEdit, onEdit, onGenerate, onCreate }) {
  if (isLoading) {
    return (
      <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
        {Array(3).fill(0).map((_, index) => <Skeleton key={index} className="h-40 rounded-xl" />)}
      </div>
    );
  }

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between gap-2">
        <p className="text-sm text-muted-foreground">
          {templates.length} modelo(s) no escritório · variáveis preenchidas automaticamente
        </p>
        {canEdit && (
          <Button size="sm" onClick={onCreate}>
            <Plus className="h-3.5 w-3.5 mr-1.5" /> Novo modelo
          </Button>
        )}
      </div>

      {templates.length === 0 ? (
        <div className="py-16 text-center bg-card rounded-xl border">
          <Layers className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhum modelo cadastrado ainda</p>
          <p className="text-xs text-muted-foreground/70 mt-1">Os 4 modelos essenciais são criados automaticamente na primeira visita.</p>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
          {templates.map((template) => (
            <Card key={template.id} className="hover:shadow-sm transition-shadow">
              <CardContent className="p-4 space-y-2.5">
                <div className="flex items-start gap-2">
                  <div className="h-8 w-8 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
                    <FileText className="h-4 w-4 text-primary/70" />
                  </div>
                  <div className="min-w-0 flex-1">
                    <p className="text-sm font-semibold leading-snug line-clamp-2">{template.title}</p>
                    <p className="text-[11px] text-muted-foreground truncate">
                      {categoryLabel(template.category)}{template.practice_area ? ` · ${template.practice_area}` : ''}
                    </p>
                  </div>
                  {template.active === false && <Badge variant="outline" className="text-[10px]">Inativo</Badge>}
                </div>

                <p className="text-[11px] text-muted-foreground line-clamp-3 whitespace-pre-wrap">
                  {String(template.content || '').replace(/\{\{|\}\}/g, '').slice(0, 160)}
                </p>

                <div className="flex items-center justify-between pt-1">
                  <span className="text-[10px] text-muted-foreground">versão {template.version || 1}</span>
                  <div className="flex items-center gap-1">
                    {canEdit && (
                      <Button variant="ghost" size="sm" onClick={() => onEdit(template)}>
                        <Pencil className="h-3.5 w-3.5 mr-1" /> Editar
                      </Button>
                    )}
                    <Button size="sm" onClick={() => onGenerate(template)}>
                      <FileSignature className="h-3.5 w-3.5 mr-1" /> Gerar
                    </Button>
                  </div>
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
