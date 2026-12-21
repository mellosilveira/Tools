import { httpClient, keysToCamel, resolveApiUrl, withDualCase } from './httpClient';

function parseSort(sort) {
  if (!sort || typeof sort !== 'string') return {};
  if (sort.startsWith('-')) {
    return { sortOrder: 'Desc', orderBy: sort.slice(1) };
  }
  return { sortOrder: 'Asc', orderBy: sort };
}

function buildFilterQuery(filter = {}, sort, limit) {
  const query = {};
  if (filter && typeof filter === 'object') {
    const camelFilter = keysToCamel(filter);
    for (const [key, value] of Object.entries(camelFilter)) {
      if (value === undefined || value === null || value === '') continue;
      if (typeof value === 'object' && !Array.isArray(value)) continue;
      query[key] = value;
    }
  }
  const { sortOrder } = parseSort(sort);
  if (sortOrder) query.sortOrder = sortOrder;
  if (limit && Number.isFinite(Number(limit))) query.limit = Number(limit);
  return query;
}

function extractPagedItems(result) {
  if (Array.isArray(result)) return result.map(withDualCase);
  if (Array.isArray(result?.data)) return result.data.map(withDualCase);
  return [];
}

function createCrudResource(basePath) {
  return {
    basePath,
    async list(sort, limit) {
      const res = await httpClient.get(basePath, {
        query: buildFilterQuery({}, sort, limit),
        unwrap: false,
      });
      return extractPagedItems(res);
    },
    async listPaged(query = {}) {
      const res = await httpClient.get(basePath, { query, unwrap: false });
      const items = extractPagedItems(res);
      return {
        items,
        totalCount: res?.totalCount ?? items.length,
        pageNumber: res?.pageNumber ?? 1,
        pageSize: res?.pageSize ?? items.length,
      };
    },
    async filter(filterObj = {}, sort, limit) {
      const res = await httpClient.get(basePath, {
        query: buildFilterQuery(filterObj, sort, limit),
        unwrap: false,
      });
      return extractPagedItems(res);
    },
    async count(filterObj = {}) {
      const res = await httpClient.get(basePath, {
        query: { ...buildFilterQuery(filterObj, undefined, 1) },
        unwrap: false,
      });
      if (typeof res?.totalCount === 'number') return res.totalCount;
      return extractPagedItems(res).length;
    },
    async get(id) {
      const data = await httpClient.get(`${basePath}/${id}`);
      return withDualCase(data);
    },
    async create(payload) {
      const body = keysToCamel(payload);
      const data = await httpClient.post(basePath, body);
      if (typeof data === 'number' || typeof data === 'string') {
        return { ...withDualCase(payload), id: data };
      }
      return withDualCase(data);
    },
    async bulkCreate(items) {
      const results = [];
      for (const item of items || []) {
        results.push(await this.create(item));
      }
      return results;
    },
    async update(id, payload) {
      const body = keysToCamel({ ...payload, id: Number.isFinite(Number(id)) ? Number(id) : id });
      const data = await httpClient.put(`${basePath}/${id}`, body);
      return data ? withDualCase(data) : { ...withDualCase(payload), id };
    },
    async bulkUpdate(items) {
      const results = [];
      for (const item of items || []) {
        if (!item?.id) continue;
        const { id, ...rest } = item;
        results.push(await this.update(id, rest));
      }
      return results;
    },
    async delete(id) {
      return httpClient.delete(`${basePath}/${id}`);
    },
  };
}

export const legalApi = {
  // Core / CRM / Cases / Deadlines / DJEN
  clients: createCrudResource('/api/v1/legal/clients'),
  leads: createCrudResource('/api/v1/legal/leads'),
  cases: createCrudResource('/api/v1/legal/cases'),
  caseMovements: createCrudResource('/api/v1/legal/case-movements'),
  caseTasks: createCrudResource('/api/v1/legal/case-tasks'),
  caseComments: createCrudResource('/api/v1/legal/case-comments'),
  deadlines: createCrudResource('/api/v1/legal/deadlines'),
  holidays: createCrudResource('/api/v1/legal/holidays'),
  monitoredOabs: createCrudResource('/api/v1/legal/monitored-oabs'),
  publications: createCrudResource('/api/v1/legal/publications'),
  accessLevels: createCrudResource('/api/v1/legal/access-levels'),

  dashboard: {
    async summary() {
      const data = await httpClient.get('/api/v1/legal/dashboard/summary');
      return withDualCase(data);
    },
  },

  // Documents & Contracts
  documentTemplates: createCrudResource('/api/v1/legal/document-templates'),
  contracts: createCrudResource('/api/v1/legal/contracts'),
  documents: {
    ...createCrudResource('/api/v1/legal/documents'),
    async getDownloadUrl(id) {
      const res = await httpClient.get(`/api/v1/legal/documents/${id}/download-url`);
      const signedPath = res?.url || res?.signedUrl || '';
      return {
        ...withDualCase(res),
        url: resolveApiUrl(signedPath),
        signed_url: resolveApiUrl(signedPath),
      };
    },
    async uploadFile(file, { identifier = 'legal-document', context = 'documents', externalIdentifier } = {}) {
      const formData = new FormData();
      formData.append('file', file);
      formData.append('identifier', identifier);
      formData.append('context', context);
      if (externalIdentifier) formData.append('externalIdentifier', externalIdentifier);
      const data = await httpClient.upload('/api/v1/storage-entry-metadata', formData);
      return withDualCase(data);
    },
  },
  documentComments: createCrudResource('/api/v1/legal/document-comments'),
  documentRequests: createCrudResource('/api/v1/legal/document-requests'),

  // Finance
  finance: {
    agreements: createCrudResource('/api/v1/legal/finance/agreements'),
    transactions: createCrudResource('/api/v1/legal/finance/transactions'),
    timeEntries: createCrudResource('/api/v1/legal/finance/time-entries'),

    async createAgreementWithInstallments(payload) {
      const data = await httpClient.post('/api/v1/legal/finance/agreements/with-installments', keysToCamel(payload));
      return withDualCase(data);
    },
    async settleTransaction(id, payload = {}) {
      const data = await httpClient.post(`/api/v1/legal/finance/transactions/${id}/settle`, keysToCamel(payload));
      return withDualCase(data);
    },
    async billTimeEntries(payload) {
      const data = await httpClient.post('/api/v1/legal/finance/time-entries/bill', keysToCamel(payload));
      return withDualCase(data);
    },
    async summary() {
      const data = await httpClient.get('/api/v1/legal/finance/summary');
      return withDualCase(data);
    },
    async exportCsv({ status, transactionType } = {}) {
      const response = await httpClient.get('/api/v1/legal/finance/export-csv', {
        query: { status, transactionType },
        rawResponse: true,
      });
      return response.blob();
    },
    async reports() {
      const data = await httpClient.get('/api/v1/legal/finance/reports');
      return withDualCase(data);
    },
  },

  // Banking & Reconciliation (OFX, Stone, Pagar.me V5)
  banking: {
    async listAccounts() {
      const data = await httpClient.get('/api/v1/legal/banking/accounts');
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
    async createAccount(payload) {
      const data = await httpClient.post('/api/v1/legal/banking/accounts', keysToCamel(payload));
      return withDualCase(data);
    },
    async deleteAccount(id) {
      return httpClient.delete(`/api/v1/legal/banking/accounts/${id}`);
    },
    async saveConnection(id, payload) {
      const data = await httpClient.post(`/api/v1/legal/banking/accounts/${id}/connection`, keysToCamel(payload));
      return withDualCase(data);
    },
    async syncAccount(id) {
      const data = await httpClient.post(`/api/v1/legal/banking/accounts/${id}/sync`, {});
      return withDualCase(data);
    },
    async importOfx(id, file) {
      const formData = new FormData();
      formData.append('file', file);
      const data = await httpClient.upload(`/api/v1/legal/banking/accounts/${id}/import-ofx`, formData);
      return withDualCase(data);
    },
    async listTransactions({ bankAccountId, status } = {}) {
      const data = await httpClient.get('/api/v1/legal/banking/transactions', {
        query: { bankAccountId, status },
      });
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
    async getCandidates(bankAccountId) {
      const data = await httpClient.get('/api/v1/legal/banking/reconciliation/candidates', {
        query: bankAccountId ? { bankAccountId } : undefined,
      });
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
    async matchReconciliation(payload) {
      const data = await httpClient.post('/api/v1/legal/banking/reconciliation/match', keysToCamel(payload));
      return withDualCase(data);
    },
    async ignoreTransaction(bankTransactionId) {
      return httpClient.post(`/api/v1/legal/banking/reconciliation/ignore/${bankTransactionId}`, {});
    },
    async processInbox() {
      const data = await httpClient.post('/api/v1/legal/banking/reconciliation/process-inbox', {});
      return withDualCase(data);
    },
    async createCharge(financialTransactionId, payload = {}) {
      const data = await httpClient.post(
        `/api/v1/legal/banking/charges/${financialTransactionId}`,
        keysToCamel(payload)
      );
      return withDualCase(data);
    },
    async createSubscription(feeAgreementId, payload = {}) {
      const data = await httpClient.post(
        `/api/v1/legal/banking/subscriptions/${feeAgreementId}`,
        keysToCamel(payload)
      );
      return withDualCase(data);
    },
    async listWebhooks(status) {
      const data = await httpClient.get('/api/v1/legal/banking/webhooks', {
        query: status ? { status } : undefined,
      });
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
  },

  // Integrations & secret-safe configs
  aiConfigs: createCrudResource('/api/v1/legal/ai-configs'),
  integrationSettings: createCrudResource('/api/v1/legal/integration-settings'),

  integrations: {
    async aiExecute(payload) {
      const data = await httpClient.post('/api/v1/legal/integrations/ai/execute', keysToCamel(payload));
      return withDualCase(data);
    },
    async aiTest() {
      const data = await httpClient.post('/api/v1/legal/integrations/ai/test', {});
      return withDualCase(data);
    },
    async aiExpandQuestionSearch(query) {
      const data = await httpClient.post('/api/v1/legal/integrations/ai/expand-question-search', { query });
      return withDualCase(data);
    },
    async bcbIndices({ index, startDate, endDate }) {
      const data = await httpClient.get('/api/v1/legal/integrations/bcb/indices', {
        query: { index, startDate, endDate },
      });
      return withDualCase(data);
    },
    async bcbCalculate(payload) {
      const data = await httpClient.post('/api/v1/legal/integrations/bcb/calculate', keysToCamel(payload));
      return withDualCase(data);
    },
    async brasilApiCnpj(cnpj) {
      const digits = String(cnpj || '').replace(/\D/g, '');
      const data = await httpClient.get(`/api/v1/legal/integrations/brasil-api/cnpj/${encodeURIComponent(digits)}`);
      return withDualCase(data);
    },
    async brasilApiCep(cep) {
      const digits = String(cep || '').replace(/\D/g, '');
      const data = await httpClient.get(`/api/v1/legal/integrations/brasil-api/cep/${encodeURIComponent(digits)}`);
      return withDualCase(data);
    },
    async brasilApiBanks() {
      const data = await httpClient.get('/api/v1/legal/integrations/brasil-api/banks');
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
    async brasilApiHolidays(year) {
      const data = await httpClient.get(`/api/v1/legal/integrations/brasil-api/holidays/${encodeURIComponent(year)}`);
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
    async datajudQuery(payload) {
      const data = await httpClient.post('/api/v1/legal/integrations/datajud/query', keysToCamel(payload));
      return withDualCase(data);
    },
    async djenQuery(payload) {
      const data = await httpClient.post('/api/v1/legal/integrations/djen/query', keysToCamel(payload));
      return withDualCase(data);
    },
    async djenSync(payload = {}) {
      const data = await httpClient.post('/api/v1/legal/integrations/djen/sync', keysToCamel(payload));
      return withDualCase(data);
    },
    async setUserAccess(payload) {
      const data = await httpClient.post('/api/v1/legal/integrations/access/set', keysToCamel(payload));
      return withDualCase(data);
    },
  },

  // Training (enabled strictly when host public-config enableTraining === true)
  training: {
    contests: createCrudResource('/api/v1/legal/training/contests'),
    questions: {
      ...createCrudResource('/api/v1/legal/training/questions'),
      async importQuestions(payload) {
        const data = await httpClient.post('/api/v1/legal/training/questions/import', keysToCamel(payload));
        return withDualCase(data);
      },
    },
    questionOptions: createCrudResource('/api/v1/legal/training/question-options'),
    answers: createCrudResource('/api/v1/legal/training/answers'),
    trails: createCrudResource('/api/v1/legal/training/trails'),
    progress: createCrudResource('/api/v1/legal/training/progress'),
    async leaderboard(limit = 20) {
      const data = await httpClient.get('/api/v1/legal/training/leaderboard', { query: { limit } });
      return Array.isArray(data) ? data.map(withDualCase) : [];
    },
    async submitAnswer(payload) {
      const data = await httpClient.post('/api/v1/legal/training/sessions/answer', keysToCamel(payload));
      return withDualCase(data);
    },
  },
};
