import { createClientFromRequest } from 'npm:@base44/sdk@0.8.54';

const ROLES = [
  'admin',
  'admin_profissional',
  'gerente',
  'profissional',
  'leitura_profissional',
  'admin_estudos',
  'estudante',
  'convidado'
];

const LEVELS = ['público', 'interno', 'confidencial', 'restrito'];

// Campos de confiança do usuário (company_id, allowed_levels) só podem ser gravados
// aqui: o chamador precisa ser administrador do escritório e os valores são validados
// contra registros existentes antes de qualquer escrita com service role.
export default async function (req) {
  try {
    const base44 = createClientFromRequest(req);

    const caller = await base44.auth
      .me()
      .catch((e) => (e.status === 401 ? null : Promise.reject(e)));
    if (!caller) {
      return Response.json({ error: 'Unauthorized' }, { status: 401 });
    }
    if (caller.role !== 'admin') {
      return Response.json(
        { error: 'Somente o administrador do escritório pode alterar permissões de usuários.' },
        { status: 403 }
      );
    }

    const body = await req.json().catch(() => ({}));
    const userId = typeof body.user_id === 'string' ? body.user_id.trim() : '';
    if (!userId) {
      return Response.json({ error: 'user_id é obrigatório' }, { status: 400 });
    }

    const target = await base44.asServiceRole.entities.User
      .get(userId)
      .catch((e) => (e.status === 404 ? null : Promise.reject(e)));
    if (!target) {
      return Response.json({ error: 'Usuário não encontrado' }, { status: 404 });
    }

    const patch = {};

    if (body.role !== undefined) {
      if (!ROLES.includes(body.role)) {
        return Response.json({ error: 'Perfil de acesso inválido' }, { status: 400 });
      }
      patch.role = body.role;
    }

    if (body.can_access_study !== undefined) {
      patch.can_access_study = body.can_access_study === true;
    }

    if (body.allowed_levels !== undefined) {
      const requested = Array.isArray(body.allowed_levels) ? body.allowed_levels : [];
      const levels = [...new Set(requested.filter((level) => LEVELS.includes(level)))];
      if (!levels.length) {
        return Response.json({ error: 'Níveis de confidencialidade inválidos' }, { status: 400 });
      }
      patch.allowed_levels = levels;
    }

    if (body.company_id !== undefined) {
      const companyId = typeof body.company_id === 'string' ? body.company_id.trim() : '';
      if (companyId) {
        const company = await base44.asServiceRole.entities.Company
          .get(companyId)
          .catch((e) => (e.status === 404 ? null : Promise.reject(e)));
        if (!company) {
          return Response.json({ error: 'Empresa inválida' }, { status: 400 });
        }
        patch.company_id = company.id;
        patch.company_name = company.name || '';
      } else {
        patch.company_id = '';
        patch.company_name = '';
      }
    }

    if (body.linked_client_id !== undefined) {
      const clientId = typeof body.linked_client_id === 'string' ? body.linked_client_id.trim() : '';
      if (clientId) {
        const client = await base44.asServiceRole.entities.Client
          .get(clientId)
          .catch((e) => (e.status === 404 ? null : Promise.reject(e)));
        if (!client) {
          return Response.json({ error: 'Cliente inválido' }, { status: 400 });
        }
        patch.linked_client_id = client.id;
        patch.linked_client_name = client.name || '';
      } else {
        patch.linked_client_id = '';
        patch.linked_client_name = '';
      }
    }

    if (!Object.keys(patch).length) {
      return Response.json({ error: 'Nenhum campo válido para atualizar' }, { status: 400 });
    }

    const updated = await base44.asServiceRole.entities.User.update(userId, patch);

    return Response.json({
      user: {
        id: updated.id,
        role: updated.role,
        company_id: updated.company_id,
        company_name: updated.company_name,
        allowed_levels: updated.allowed_levels,
        can_access_study: updated.can_access_study,
        linked_client_id: updated.linked_client_id,
        linked_client_name: updated.linked_client_name
      }
    });
  } catch (error) {
    return Response.json({ error: error.message }, { status: 500 });
  }
}
