import { httpClient, tokenStore, withDualCase, resolveApiUrl } from './httpClient';

function extractTokenValue(result) {
  if (!result) return null;
  if (typeof result === 'string') return result;
  return result.value || result.token || result.accessToken || result.access_token || null;
}

function storeIssuedToken(result) {
  if (!result) return null;
  const requiresMfa = Boolean(result.requiresMfa ?? result.requires_mfa);
  const value = extractTokenValue(result);
  if (requiresMfa && value) {
    tokenStore.setMfaChallenge(value);
    return { requiresMfa: true, challengeToken: value, expiresOn: result.expiresOn || result.expires_on || null };
  }
  if (value) {
    tokenStore.setAccessToken(value);
    if (result.refreshToken || result.refresh_token) {
      tokenStore.setRefreshToken(result.refreshToken || result.refresh_token);
    }
    tokenStore.setMfaChallenge(null);
  }
  return { requiresMfa: false, token: value, expiresOn: result.expiresOn || result.expires_on || null };
}

function normalizeUserProfile(raw) {
  if (!raw) return null;
  const dual = withDualCase(raw);
  const companyRole = raw.companyRole ?? raw.company_role ?? null;
  const role = raw.role ?? (raw.isSuperuser ? 'admin' : companyRole || 'convidado');
  return {
    ...dual,
    id: raw.id,
    username: raw.username,
    email: raw.email,
    full_name: raw.fullName ?? raw.full_name ?? raw.username ?? raw.email ?? '',
    fullName: raw.fullName ?? raw.full_name ?? raw.username ?? raw.email ?? '',
    avatar_url: raw.avatarUrl ?? raw.avatar_url ?? null,
    is_superuser: Boolean(raw.isSuperuser ?? raw.is_superuser),
    company_id: raw.companyId ?? raw.company_id ?? null,
    companyId: raw.companyId ?? raw.company_id ?? null,
    company_role: companyRole,
    role,
    email_verified: Boolean(raw.emailVerified ?? raw.email_verified),
    mfa_enabled: Boolean(raw.mfaEnabled ?? raw.mfa_enabled),
    mfa_verified: Boolean(raw.mfaVerified ?? raw.mfa_verified),
  };
}

export const authApi = {
  async getPublicConfig() {
    const config = await httpClient.get('/api/v1/auth/public-config', { skipAuth: true, unwrap: false });
    return {
      enableEngineering: Boolean(config?.enableEngineering),
      enableLegal: config?.enableLegal !== false,
      enableTraining: Boolean(config?.enableTraining),
      externalAuthProviders: Array.isArray(config?.externalAuthProviders) ? config.externalAuthProviders : [],
      useMockExternalAuth: Boolean(config?.useMockExternalAuth),
    };
  },

  async login({ username, email, password }) {
    const result = await httpClient.post(
      '/api/v1/auth/login',
      { username: (username || email || '').trim(), password },
      { skipAuth: true, skipRefresh: true }
    );
    return storeIssuedToken(result);
  },

  async register({ username, email, password, fullName }) {
    const effectiveEmail = (email || '').trim().toLowerCase();
    const effectiveUsername = (username || effectiveEmail).trim();
    const result = await httpClient.post(
      '/api/v1/auth/register',
      {
        username: effectiveUsername,
        email: effectiveEmail || undefined,
        password,
        fullName: fullName || undefined,
      },
      { skipAuth: true, skipRefresh: true }
    );
    return storeIssuedToken(result);
  },

  async refresh(token) {
    const target = token || tokenStore.getAccessToken();
    if (!target) return null;
    const result = await httpClient.post('/api/v1/auth/refresh', { token: target }, { skipAuth: true, skipRefresh: true });
    return storeIssuedToken(result);
  },

  async validateToken(token) {
    return httpClient.post('/api/v1/auth/validate', { token }, { skipAuth: true, skipRefresh: true });
  },

  async me() {
    const raw = await httpClient.get('/api/v1/auth/me');
    const user = normalizeUserProfile(raw);
    if (user?.companyId && !tokenStore.getCompanyId()) {
      tokenStore.setCompanyId(user.companyId);
    }
    return user;
  },

  setToken(token) {
    tokenStore.setAccessToken(token);
  },

  getToken() {
    return tokenStore.getAccessToken();
  },

  isAuthenticated() {
    return Boolean(tokenStore.getAccessToken());
  },

  logout() {
    tokenStore.clearAll();
  },

  async forgotPassword(email) {
    return httpClient.post('/api/v1/auth/forgot-password', { email }, { skipAuth: true, skipRefresh: true });
  },

  async resetPassword({ token, resetToken, newPassword }) {
    return httpClient.post(
      '/api/v1/auth/reset-password',
      { token: token || resetToken, newPassword },
      { skipAuth: true, skipRefresh: true }
    );
  },

  async verifyEmail(token) {
    return httpClient.post('/api/v1/auth/verify-email', { token }, { skipAuth: true, skipRefresh: true });
  },

  async resendVerification(email) {
    return httpClient.post('/api/v1/auth/resend-verification', { email }, { skipAuth: true, skipRefresh: true });
  },

  mfa: {
    status: () => httpClient.get('/api/v1/auth/mfa/status'),
    setup: () => httpClient.post('/api/v1/auth/mfa/setup', {}),
    async confirm(code) {
      const result = await httpClient.post('/api/v1/auth/mfa/confirm', { code });
      return storeIssuedToken(result);
    },
    async verify(challengeToken, code) {
      const effectiveChallenge = challengeToken || tokenStore.getMfaChallenge();
      const result = await httpClient.post(
        '/api/v1/auth/mfa/verify',
        { challengeToken: effectiveChallenge, code },
        { skipAuth: true, skipRefresh: true }
      );
      return storeIssuedToken(result);
    },
    disable: ({ code, password } = {}) => httpClient.post('/api/v1/auth/mfa/disable', { code, password }),
  },

  external: {
    providers: () => httpClient.get('/api/v1/auth/external/providers', { skipAuth: true }),
    linked: () => httpClient.get('/api/v1/auth/external/linked'),
    authorize: (provider, redirectUri) =>
      httpClient.get(`/api/v1/auth/external/${encodeURIComponent(provider)}/authorize`, {
        query: { redirectUri },
        skipAuth: true,
      }),
    async callback(provider, { code, redirectUri, state, codeVerifier }) {
      const result = await httpClient.post(
        `/api/v1/auth/external/${encodeURIComponent(provider)}/callback`,
        { code, redirectUri, state, codeVerifier },
        { skipAuth: true, skipRefresh: true }
      );
      const tokenPayload = result?.token || result?.accessToken || result;
      if (tokenPayload?.value || tokenPayload?.requiresMfa) {
        const stored = storeIssuedToken(tokenPayload);
        return { ...result, ...stored };
      }
      return result;
    },
    link: (provider, { code, redirectUri, state, codeVerifier }) =>
      httpClient.post(`/api/v1/auth/external/${encodeURIComponent(provider)}/link`, {
        code,
        redirectUri,
        state,
        codeVerifier,
      }),
    async confirmLink(provider, confirmationToken) {
      const result = await httpClient.post(
        `/api/v1/auth/external/${encodeURIComponent(provider)}/confirm-link`,
        { confirmationToken },
        { skipAuth: true, skipRefresh: true }
      );
      return storeIssuedToken(result);
    },
    unlink: (provider) =>
      httpClient.delete(`/api/v1/auth/external/${encodeURIComponent(provider)}/link`),
  },

  companies: {
    async mine() {
      const items = await httpClient.get('/api/v1/companies/mine');
      return Array.isArray(items) ? items.map(withDualCase) : [];
    },
    async current() {
      const company = await httpClient.get('/api/v1/companies/current');
      return withDualCase(company);
    },
    create: (payload) => httpClient.post('/api/v1/companies', payload),
    updateCurrent: (payload) => httpClient.put('/api/v1/companies/current', payload),
    async switch(companyId) {
      const result = await httpClient.post('/api/v1/companies/switch', { companyId: Number(companyId) });
      tokenStore.setCompanyId(companyId);
      return storeIssuedToken(result);
    },
    async members() {
      const items = await httpClient.get('/api/v1/companies/members');
      return Array.isArray(items) ? items.map(withDualCase) : [];
    },
    async pendingApprovals() {
      const items = await httpClient.get('/api/v1/companies/pending-approvals');
      return Array.isArray(items) ? items.map(withDualCase) : [];
    },
    inviteMember: ({ email, role = 'profissional', accessLevel = 'interno' }) =>
      httpClient.post('/api/v1/companies/members/invite', { email, role, accessLevel }),
    updateMember: (membershipId, payload) =>
      httpClient.put(`/api/v1/companies/members/${membershipId}`, payload),
    acceptInvite: (token) =>
      httpClient.post('/api/v1/companies/invites/accept', { token }),
  },

  auditLogs: {
    async list({ entityName, action, userId, from, to, page = 1, pageSize = 50 } = {}) {
      const paged = await httpClient.get('/api/v1/audit-logs', {
        query: { entityName, action, userId, from, to, page, pageSize },
        unwrap: false,
      });
      const items = Array.isArray(paged?.data) ? paged.data.map(withDualCase) : [];
      return {
        items,
        totalCount: paged?.totalCount ?? items.length,
        pageNumber: paged?.pageNumber ?? page,
        pageSize: paged?.pageSize ?? pageSize,
      };
    },
  },

  buildSignedDownloadUrl(relativePath) {
    return resolveApiUrl(relativePath);
  },
};
