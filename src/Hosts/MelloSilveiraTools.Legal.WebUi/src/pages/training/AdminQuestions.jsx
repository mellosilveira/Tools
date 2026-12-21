import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Navigate } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Plus } from 'lucide-react';
import ExamContestManager from '@/components/training/admin/ExamContestManager';
import QuestionManager from '@/components/training/admin/QuestionManager';
import JsonImport from '@/components/training/admin/JsonImport';
import StudyTrailManager from '@/components/training/admin/StudyTrailManager';
import BackHeader from '@/components/layout/BackHeader';

export default function AdminQuestions() {
  const { canManageStudyContent, isLoading } = useAccessControl();

  if (isLoading) return null;
  if (!canManageStudyContent) return <Navigate to="/training" replace />;

  return (
    <div className="space-y-6 max-w-5xl">
      <BackHeader title="Administrar" backPath="/training" />
      <div>
        <h1 className="font-heading text-2xl font-bold">Gerenciar Conteúdo de Treino</h1>
        <p className="text-sm text-muted-foreground mt-1">Adicione provas, concursos e questões para os usuários</p>
      </div>

      <Tabs defaultValue="exams">
        <TabsList className="w-full max-w-lg">
          <TabsTrigger value="exams" className="flex-1">Provas</TabsTrigger>
          <TabsTrigger value="questions" className="flex-1">Questões</TabsTrigger>
          <TabsTrigger value="import" className="flex-1">Importar JSON</TabsTrigger>
          <TabsTrigger value="trails" className="flex-1">Trilhas</TabsTrigger>
        </TabsList>
        <TabsContent value="exams" className="mt-6">
          <ExamContestManager />
        </TabsContent>
        <TabsContent value="questions" className="mt-6">
          <QuestionManager />
        </TabsContent>
        <TabsContent value="import" className="mt-6">
          <JsonImport />
        </TabsContent>
        <TabsContent value="trails" className="mt-6">
          <StudyTrailManager />
        </TabsContent>
      </Tabs>
    </div>
  );
}
