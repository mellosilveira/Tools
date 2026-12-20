import React from 'react';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import TimeEntryForm from '@/components/finance/TimeEntryForm';

export default function TaskTimeEntryDialog({ open, onOpenChange, task }) {
  const defaults = task ? {
    case_id: task.case_id,
    case_title: task.case_title,
    client_id: task.client_id,
    client_name: task.client_name,
    description: task.title,
    duration_minutes: 60,
  } : {};

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading">Registrar no Timesheet</DialogTitle>
          <DialogDescription>
            Apontamento pré-preenchido a partir da tarefa concluída. Ajuste a duração e salve.
          </DialogDescription>
        </DialogHeader>
        <TimeEntryForm
          key={task?.id || 'empty'}
          defaults={defaults}
          onDone={() => onOpenChange(false)}
          onCancel={() => onOpenChange(false)}
        />
      </DialogContent>
    </Dialog>
  );
}
