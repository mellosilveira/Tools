import React, { useState, useEffect } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useNavigate, Navigate } from 'react-router-dom';
import DocumentForm from '@/components/documents/DocumentForm';
import { useAccessControl } from '@/hooks/useAccessControl';
import { toast } from 'sonner';
import BackHeader from '@/components/layout/BackHeader';

export default function UploadDocument() {
    const navigate = useNavigate();
    const queryClient = useQueryClient();
    const { canManageProfessionalContent, currentUser, allowedLevels, canCreateDocument, isLoading: loadingAccess } = useAccessControl();
    const urlParams = new URLSearchParams(window.location.search);
    const editId = urlParams.get('edit');
    const presetClientId = urlParams.get('client') || '';
    const presetCaseId = urlParams.get('case') || '';

    const { data: editDoc } = useQuery({
        queryKey: ['document', editId],
        queryFn: async () => {
            if (!editId) return null;
            const docs = await apiClient.entities.Document.filter({ id: editId });
            return docs[0] || null;
        },
        enabled: !!editId,
    });

    const createMutation = useMutation({
        mutationFn: (data) => apiClient.entities.Document.create({ ...data, status: 'em_revisão', company_id: currentUser?.company_id || '', company_name: currentUser?.company_name || '' }),
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['documents'] });
            toast.success('Documento enviado para aprovação');
            navigate('/documents');
        },
        onError: () => toast.error('Erro ao enviar documento'),
    });

    const updateMutation = useMutation({
        mutationFn: ({ id, data }) => apiClient.entities.Document.update(id, data),
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['documents'] });
            toast.success('Documento atualizado com sucesso');
            navigate('/documents');
        },
        onError: () => toast.error('Erro ao atualizar documento'),
    });

    const handleSubmit = (data) => {
        if (editId && editDoc) {
            updateMutation.mutate({ id: editDoc.id, data });
        } else {
            createMutation.mutate(data);
        }
    };

    if (loadingAccess) return null;
    if (!canCreateDocument) return <Navigate to="/documents" replace />;

    return (
        <div className="max-w-3xl mx-auto">
            <BackHeader title="Documento" backPath={presetCaseId ? `/cases/${presetCaseId}` : '/documents'} />
            <div className="mb-6">
                <h1 className="font-heading text-2xl font-bold">
                    {editId ? 'Editar Documento' : 'Cadastrar Documento'}
                </h1>
                <p className="text-sm text-muted-foreground mt-1">
                    {editId ? 'Atualize as informações do documento' : 'Preencha os dados — o documento ficará em revisão até ser aprovado por um administrador'}
                </p>
            </div>
            <DocumentForm
                document={editDoc}
                onSubmit={handleSubmit}
                onCancel={() => navigate(-1)}
                isSubmitting={createMutation.isPending || updateMutation.isPending}
                isAdmin={canManageProfessionalContent}
                allowedLevels={allowedLevels}
                defaultClientId={presetClientId}
                defaultCaseId={presetCaseId}
            />
        </div>
    );
}