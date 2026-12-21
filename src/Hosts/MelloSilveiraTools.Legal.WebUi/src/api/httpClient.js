const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || '').replace(/\/+$/, '');

const STORAGE_KEYS = {
  accessToken: 'ms_legal_access_token',
  refreshToken: 'ms_legal_refresh_token',
  companyId: 'ms_legal_company_id',
  mfaChallenge: 'ms_legal_mfa_challenge',
};

export const MFA_REQUIRED_EVENT = 'ms:mfa-required';
export const AUTH_UNAUTHORIZED_EVENT = 'ms:auth-unauthorized';

const isBrowser = typeof window !== 'undefined';

function getStorage(session = false) {
  if (!isBrowser) return null;
  try {
    return session ? window.sessionStorage : window.localStorage;
  } catch {
    return null;
  }
}

export const tokenStore = {
  getAccessToken() {
    return getStorage()?.getItem(STORAGE_KEYS.accessToken) || null;
  },
  setAccessToken(token) {
    const store = getStorage();
    if (!store) return;
    if (token) store.setItem(STORAGE_KEYS.accessToken, token);
    else store.removeItem(STORAGE_KEYS.accessToken);
  },
  getRefreshToken() {
    return getStorage()?.getItem(STORAGE_KEYS.refreshToken) || null;
  },
  setRefreshToken(token) {
    const store = getStorage();
    if (!store) return;
    if (token) store.setItem(STORAGE_KEYS.refreshToken, token);
    else store.removeItem(STORAGE_KEYS.refreshToken);
  },
  getCompanyId() {
    return getStorage()?.getItem(STORAGE_KEYS.companyId) || null;
  },
  setCompanyId(companyId) {
    const store = getStorage();
    if (!store) return;
    if (companyId !== null && companyId !== undefined && companyId !== '') {
      store.setItem(STORAGE_KEYS.companyId, String(companyId));
    } else {
      store.removeItem(STORAGE_KEYS.companyId);
    }
  },
  getMfaChallenge() {
    return getStorage(true)?.getItem(STORAGE_KEYS.mfaChallenge) || null;
  },
  setMfaChallenge(token) {
    const store = getStorage(true);
    if (!store) return;
    if (token) store.setItem(STORAGE_KEYS.mfaChallenge, token);
    else store.removeItem(STORAGE_KEYS.mfaChallenge);
  },
  clearAuth() {
    this.setAccessToken(null);
    this.setRefreshToken(null);
    this.setMfaChallenge(null);
  },
  clearAll() {
    this.clearAuth();
    this.setCompanyId(null);
  },
};

export class ApiError extends Error {
  constructor(message, { status = 0, code = null, data = null, messages = [] } = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.data = data;
    this.messages = messages;
  }
}

export function buildUrl(path, query) {
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  const base = `${API_BASE_URL}${normalizedPath}`;
  if (!query || typeof query !== 'object') return base;

  const params = new URLSearchParams();
  Object.entries(query).forEach(([key, value]) => {
    if (value === undefined || value === null || value === '') return;
    if (Array.isArray(value)) {
      value.forEach((item) => {
        if (item !== undefined && item !== null && item !== '') {
          params.append(key, String(item));
        }
      });
    } else {
      params.append(key, String(value));
    }
  });

  const qs = params.toString();
  return qs ? `${base}?${qs}` : base;
}

export function snakeToCamel(str) {
  return str.replace(/_([a-z0-9])/g, (_, ch) => ch.toUpperCase());
}

export function camelToSnake(str) {
  return str
    .replace(/([a-z0-9])([A-Z])/g, '$1_$2')
    .replace(/([A-Z]+)([A-Z][a-z])/g, '$1_$2')
    .toLowerCase();
}

export function keysToCamel(input) {
  if (Array.isArray(input)) return input.map(keysToCamel);
  if (input !== null && typeof input === 'object' && !(input instanceof Date)) {
    return Object.entries(input).reduce((acc, [key, value]) => {
      acc[snakeToCamel(key)] = keysToCamel(value);
      return acc;
    }, {});
  }
  return input;
}

export function keysToSnake(input) {
  if (Array.isArray(input)) return input.map(keysToSnake);
  if (input !== null && typeof input === 'object' && !(input instanceof Date)) {
    return Object.entries(input).reduce((acc, [key, value]) => {
      acc[camelToSnake(key)] = keysToSnake(value);
      return acc;
    }, {});
  }
  return input;
}

/**
 * Adds snake_case aliases alongside camelCase properties on entity records so
 * legacy UI components reading either convention work cleanly without breaking
 * typed API callers.
 */
export function withDualCase(record) {
  if (Array.isArray(record)) return record.map(withDualCase);
  if (record === null || typeof record !== 'object' || record instanceof Date) return record;

  const out = {};
  for (const [key, value] of Object.entries(record)) {
    const normalized = withDualCase(value);
    out[key] = normalized;
    const snake = camelToSnake(key);
    if (!(snake in out)) {
      out[snake] = normalized;
    }
  }
  return out;
}

function extractErrorInfo(payload, status, fallbackText) {
  const messages = Array.isArray(payload?.messages)
    ? payload.messages.filter(Boolean)
    : [];
  const code =
    payload?.code ||
    payload?.data?.code ||
    payload?.data?.outcome ||
    payload?.error?.code ||
    null;

  const message =
    messages.join(' ') ||
    payload?.message ||
    payload?.data?.message ||
    payload?.detail ||
    payload?.title ||
    payload?.error?.message ||
    fallbackText ||
    `HTTP ${status}`;

  return { message, code, messages };
}

function isResultEnvelope(payload) {
  return (
    payload !== null &&
    typeof payload === 'object' &&
    typeof payload.success === 'boolean' &&
    ('data' in payload || 'statusCode' in payload || 'messages' in payload)
  );
}

let inflightRefresh = null;

async function performTokenRefresh() {
  const currentToken = tokenStore.getAccessToken();
  const refreshToken = tokenStore.getRefreshToken();
  const tokenToSend = refreshToken || currentToken;
  if (!tokenToSend) return null;

  try {
    const response = await fetch(buildUrl('/api/v1/auth/refresh'), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ token: tokenToSend }),
    });

    if (!response.ok) {
      tokenStore.clearAuth();
      return null;
    }

    const json = await response.json().catch(() => null);
    const data = isResultEnvelope(json) ? json.data : json;
    const nextToken = data?.value || data?.token || data?.accessToken || data?.access_token;
    if (!nextToken) {
      tokenStore.clearAuth();
      return null;
    }

    tokenStore.setAccessToken(nextToken);
    if (data?.refreshToken || data?.refresh_token) {
      tokenStore.setRefreshToken(data.refreshToken || data.refresh_token);
    }
    return nextToken;
  } catch {
    return null;
  }
}

async function refreshAccessTokenOnce() {
  if (!inflightRefresh) {
    inflightRefresh = performTokenRefresh().finally(() => {
      inflightRefresh = null;
    });
  }
  return inflightRefresh;
}

export function getApiBaseUrl() {
  return API_BASE_URL;
}

export function resolveApiUrl(relativeOrAbsolute) {
  if (!relativeOrAbsolute) return '';
  if (/^https?:\/\//i.test(relativeOrAbsolute)) return relativeOrAbsolute;
  return buildUrl(relativeOrAbsolute);
}

export async function httpRequest(
  path,
  {
    method = 'GET',
    query,
    body,
    headers = {},
    token,
    companyId,
    skipAuth = false,
    skipRefresh = false,
    unwrap = true,
    rawResponse = false,
    signal,
  } = {}
) {
  const isFormData = typeof FormData !== 'undefined' && body instanceof FormData;
  const reqHeaders = new Headers(headers);

  if (!isFormData && body !== undefined && !reqHeaders.has('Content-Type')) {
    reqHeaders.set('Content-Type', 'application/json');
  }

  if (!skipAuth) {
    const bearer = token ?? tokenStore.getAccessToken();
    if (bearer && !reqHeaders.has('Authorization')) {
      reqHeaders.set('Authorization', `Bearer ${bearer}`);
    }
  }

  const effectiveCompanyId = companyId ?? tokenStore.getCompanyId();
  if (effectiveCompanyId && !reqHeaders.has('X-Company-Id')) {
    reqHeaders.set('X-Company-Id', String(effectiveCompanyId));
  }

  const init = {
    method,
    headers: reqHeaders,
    signal,
  };

  if (body !== undefined) {
    init.body = isFormData ? body : typeof body === 'string' ? body : JSON.stringify(body);
  }

  const response = await fetch(buildUrl(path, query), init);

  if (response.status === 401 && !skipAuth && !skipRefresh && !token) {
    const refreshed = await refreshAccessTokenOnce();
    if (refreshed) {
      return httpRequest(path, {
        method,
        query,
        body,
        headers,
        token: refreshed,
        companyId,
        skipAuth,
        skipRefresh: true,
        unwrap,
        rawResponse,
        signal,
      });
    }
    if (isBrowser) {
      window.dispatchEvent(new CustomEvent(AUTH_UNAUTHORIZED_EVENT));
    }
  }

  if (rawResponse) {
    if (!response.ok) {
      const text = await response.text().catch(() => '');
      throw new ApiError(text || `HTTP ${response.status}`, { status: response.status });
    }
    return response;
  }

  if (response.status === 204) {
    return null;
  }

  const contentType = response.headers.get('content-type') || '';
  const payload = contentType.includes('application/json')
    ? await response.json().catch(() => null)
    : await response.text().catch(() => null);

  if (!response.ok) {
    const { message, code, messages } = extractErrorInfo(
      typeof payload === 'object' ? payload : null,
      response.status,
      typeof payload === 'string' ? payload : response.statusText
    );

    if (response.status === 403 && code === 'mfa_required' && isBrowser) {
      window.dispatchEvent(new CustomEvent(MFA_REQUIRED_EVENT, { detail: { path, message } }));
    }

    throw new ApiError(message, { status: response.status, code, data: payload, messages });
  }

  if (isResultEnvelope(payload)) {
    if (!payload.success) {
      const { message, code, messages } = extractErrorInfo(payload, response.status, 'Request failed');
      throw new ApiError(message, { status: response.status, code, data: payload, messages });
    }
    if (!unwrap) return payload;
    return payload.data;
  }

  return payload;
}

export const httpClient = {
  get: (path, options) => httpRequest(path, { ...options, method: 'GET' }),
  post: (path, body, options) => httpRequest(path, { ...options, method: 'POST', body }),
  put: (path, body, options) => httpRequest(path, { ...options, method: 'PUT', body }),
  delete: (path, options) => httpRequest(path, { ...options, method: 'DELETE' }),
  upload: (path, formData, options) => httpRequest(path, { ...options, method: 'POST', body: formData }),
  request: httpRequest,
};
