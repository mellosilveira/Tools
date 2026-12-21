import { authApi } from './authApi';
import { legalApi } from './legalApi';
import { httpClient, resolveApiUrl, tokenStore, withDualCase } from './httpClient';

function buildCompanyAdapter() {
  return {
    async list() {
      const mine = await authApi.companies.mine();
      return mine.map((entry) => {
        const company = entry.company || entry;
        return withDualCase({
          ...company,
          membershipId: entry.membershipId ?? entry.membership_id,
          membershipRole: entry.role,
          accessLevel: entry.accessLevel ?? entry.access_level,
          membershipStatus: entry.status,
        });
      });
    },
    async filter() {
      return this.list();
    },
    async get() {
      return authApi.companies.current();
    },
    async create(payload) {
      const created = await authApi.companies.create(payload);
      return withDualCase(created);
    },
    async update(_id, payload) {
      const updated = await authApi.companies.updateCurrent(payload);
      return withDualCase(updated);
    },
    async delete() {
      throw new Error('Company deletion is not supported from the workspace client.');
    },
  };
}

function buildUserAdapter() {
  return {
    async list() {
      const members = await authApi.companies.members();
      return members.map((m) => withDualCase(m));
    },
    async filter(filterObj = {}) {
      const members = await authApi.companies.members();
      if (!filterObj || typeof filterObj !== 'object') return members;
      return members.filter((member) =>
        Object.entries(filterObj).every(([key, value]) =>
          value === undefined || value === null || value === ''
            ? true
            : String(member[key] ?? '') === String(value)
        )
      );
    },
    async get(id) {
      const members = await authApi.companies.members();
      return members.find((m) => String(m.userId ?? m.id) === String(id)) || null;
    },
    async update(membershipId, payload) {
      return authApi.companies.updateMember(membershipId, payload);
    },
    async delete(membershipId) {
      return authApi.companies.updateMember(membershipId, { isActive: false, status: 'suspended' });
    },
  };
}

function buildAuditLogAdapter() {
  return {
    async list(_sort, limit = 50) {
      const { items } = await authApi.auditLogs.list({ page: 1, pageSize: limit });
      return items;
    },
    async filter(filterObj = {}, _sort, limit = 50) {
      const { items } = await authApi.auditLogs.list({
        entityName: filterObj.entityName ?? filterObj.entity_name,
        action: filterObj.action,
        userId: filterObj.userId ?? filterObj.user_id,
        page: 1,
        pageSize: limit,
      });
      return items;
    },
    async create() {
      // Domain audit logs are written atomically server-side.
      return { ok: true };
    },
  };
}

async function invokeLegacyFunction(name, payload = {}) {
  let data;
  switch (name) {
    case 'aiGateway': {
      const action = payload.action || 'execute';
      if (action === 'test') data = await legalApi.integrations.aiTest();
      else if (action === 'expand_question_search' || action === 'expandQuestionSearch') {
        data = await legalApi.integrations.aiExpandQuestionSearch(payload.query || payload.text || '');
      } else {
        data = await legalApi.integrations.aiExecute(payload);
      }
      break;
    }
    case 'bcbIndices': {
      if (payload.action === 'calculate' || payload.principal !== undefined || payload.amount !== undefined) {
        data = await legalApi.integrations.bcbCalculate(payload);
      } else {
        data = await legalApi.integrations.bcbIndices({
          index: payload.index || payload.indice || 'IPCA',
          startDate: payload.startDate || payload.start_date,
          endDate: payload.endDate || payload.end_date,
        });
      }
      break;
    }
    case 'brasilApiLookup': {
      const kind = (payload.type || payload.kind || '').toLowerCase();
      if (kind === 'cnpj' || payload.cnpj) data = await legalApi.integrations.brasilApiCnpj(payload.value || payload.cnpj);
      else if (kind === 'cep' || payload.cep) data = await legalApi.integrations.brasilApiCep(payload.value || payload.cep);
      else if (kind === 'banks' || kind === 'bancos') data = await legalApi.integrations.brasilApiBanks();
      else if (kind === 'holidays' || kind === 'feriados') {
        data = await legalApi.integrations.brasilApiHolidays(payload.year || payload.value || new Date().getFullYear());
      } else {
        throw new Error(`Unsupported brasilApiLookup type: ${kind}`);
      }
      break;
    }
    case 'datajudQuery':
      data = await legalApi.integrations.datajudQuery(payload);
      break;
    case 'djenSync':
      if (payload.action === 'query') data = await legalApi.integrations.djenQuery(payload);
      else data = await legalApi.integrations.djenSync(payload);
      break;
    case 'setUserAccess':
      data = await legalApi.integrations.setUserAccess({
        companyId: payload.companyId ?? payload.company_id ?? Number(tokenStore.getCompanyId() || 0),
        userId: payload.userId ?? payload.user_id,
        role: payload.role,
        allowedLevels: payload.allowedLevels ?? payload.allowed_levels,
        clientId: payload.clientId ?? payload.client_id,
        canAccessStudy: payload.canAccessStudy ?? payload.can_access_study,
      });
      break;
    default:
      throw new Error(`Unknown backend integration action: ${name}`);
  }
  return { data };
}

export const apiClient = {
  auth: {
    me: () => authApi.me(),
    isAuthenticated: () => authApi.isAuthenticated(),
    setToken: (token) => authApi.setToken(token),
    loginViaEmailPassword: (email, password) => authApi.login({ username: email, password }),
    register: (payload) => authApi.register(payload),
    resetPasswordRequest: (email) => authApi.forgotPassword(email),
    resetPassword: (payload) => authApi.resetPassword(payload),
    verifyOtp: ({ token }) => authApi.verifyEmail(token),
    resendOtp: (email) => authApi.resendVerification(email),
    async loginWithProvider(provider, redirectPath = '/oauth/callback') {
      const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
      const normalizedRedirect = redirectPath.startsWith('http')
        ? redirectPath
        : `${window.location.origin}${base}${redirectPath.startsWith('/') ? redirectPath : `/${redirectPath}`}`;
      const auth = await authApi.external.authorize(provider, normalizedRedirect);
      if (auth?.authorizationUrl) {
        window.location.assign(auth.authorizationUrl);
      }
      return auth;
    },
    logout(redirectUrl) {
      authApi.logout();
      if (redirectUrl && typeof window !== 'undefined') {
        const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
        window.location.assign(`${base}/login`);
      }
    },
    redirectToLogin() {
      if (typeof window !== 'undefined') {
        const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
        window.location.assign(`${base}/login`);
      }
    },
  },
  entities: {
    Client: legalApi.clients,
    LegalLead: legalApi.leads,
    LegalCase: legalApi.cases,
    CaseMovement: legalApi.caseMovements,
    CaseTask: legalApi.caseTasks,
    CaseComment: legalApi.caseComments,
    LegalDeadline: legalApi.deadlines,
    CourtHoliday: legalApi.holidays,
    MonitoredOab: legalApi.monitoredOabs,
    OfficialPublication: legalApi.publications,
    UserAccessLevel: legalApi.accessLevels,
    DocumentTemplate: legalApi.documentTemplates,
    ContractDocument: legalApi.contracts,
    Document: legalApi.documents,
    DocumentComment: legalApi.documentComments,
    DocumentRequest: legalApi.documentRequests,
    FeeAgreement: legalApi.finance.agreements,
    FinancialTransaction: legalApi.finance.transactions,
    TimeEntry: legalApi.finance.timeEntries,
    IntegrationSetting: legalApi.integrationSettings,
    AiProviderConfig: legalApi.aiConfigs,
    ExamContest: legalApi.training.contests,
    Question: legalApi.training.questions,
    QuestionOption: legalApi.training.questionOptions,
    QuestionAnswer: legalApi.training.answers,
    StudyTrail: legalApi.training.trails,
    UserProgress: legalApi.training.progress,
    Company: buildCompanyAdapter(),
    User: buildUserAdapter(),
    AuditLog: buildAuditLogAdapter(),
  },
  functions: {
    invoke: invokeLegacyFunction,
  },
  integrations: {
    Core: {
      async UploadPrivateFile({ file, identifier = 'legal-document', context = 'documents' }) {
        const uploaded = await legalApi.documents.uploadFile(file, { identifier, context });
        return {
          file_uri: uploaded?.id ? `storage:${uploaded.id}` : '',
          storage_entry_id: uploaded?.id ?? null,
          ...uploaded,
        };
      },
      async CreateFileSignedUrl({ document_id, documentId, file_uri }) {
        const id = documentId ?? document_id;
        if (id) {
          const signed = await legalApi.documents.getDownloadUrl(id);
          return { signed_url: signed.url, expires_at: signed.expiresAtUtc ?? signed.expires_at_utc };
        }
        if (typeof file_uri === 'string' && file_uri.startsWith('storage:')) {
          const storageId = file_uri.replace('storage:', '');
          return { signed_url: resolveApiUrl(`/api/v1/storage-entry-metadata/download/${storageId}`) };
        }
        return { signed_url: resolveApiUrl(file_uri || '') };
      },
    },
  },
  users: {
    async inviteUser(email, role = 'advogado') {
      const normalizedRole = !role || role === 'profissional' ? 'advogado' : role;
      return authApi.companies.inviteMember({ email, role: normalizedRole, accessLevel: 'interno' });
    },
  },
  http: httpClient,
};
