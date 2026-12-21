import { authApi } from '@/api/authApi';
import { tokenStore } from '@/api/httpClient';

export class MfaError extends Error {
  constructor(message, status, retryAfter) {
    super(message);
    this.status = status;
    this.retryAfter = retryAfter;
  }
  get mustSignInAgain() {
    return this.status === 401;
  }
}

export function mfaSession(challenge) {
  const challengeToken = challenge?.mfa_session_token || challenge?.challengeToken || tokenStore.getMfaChallenge();

  return {
    verify: async (code) => {
      try {
        const res = await authApi.mfa.verify(challengeToken, code);
        return { access_token: res?.token };
      } catch (err) {
        throw new MfaError(err.message, err.status || 400, null);
      }
    },
    setupAuthenticator: () => authApi.mfa.setup(),
    confirmAuthenticator: async (code) => {
      const res = await authApi.mfa.confirm(code);
      return { access_token: res?.token };
    },
    status: () => authApi.mfa.status(),
    removeMethod: (_method, code) => authApi.mfa.disable({ code }),
  };
}

export async function signInToManageMfa(email, password) {
  const result = await authApi.login({ username: email, password });
  if (result?.requiresMfa) {
    return {
      mfa_required: true,
      mfa_session_token: result.challengeToken,
      mfa_methods: result.mfa_methods ?? ['totp', 'recovery_code'],
    };
  }
  return { access_token: result?.token };
}

export async function resumeMfa() {
  const challenge = tokenStore.getMfaChallenge();
  if (!challenge) return null;
  if (typeof challenge === 'object') {
    return {
      ...challenge,
      mfa_methods: challenge.mfa_methods ?? ['totp', 'recovery_code'],
    };
  }
  return {
    mfa_session_token: challenge,
    challengeToken: challenge,
    mfa_methods: ['totp', 'recovery_code'],
  };
}

export async function loadSignInOptions() {
  return authApi.getPublicConfig();
}

export async function signInWithProvider(provider, returnTo = '/oauth/callback') {
  const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
  const redirectUri = `${window.location.origin}${base}${returnTo.startsWith('/') ? returnTo : `/${returnTo}`}`;
  const auth = await authApi.external.authorize(provider, redirectUri);
  if (auth?.authorizationUrl) {
    window.location.assign(auth.authorizationUrl);
  }
}

export function finishSignIn(_accessToken, returnTo = '/') {
  const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
  const target = returnTo.startsWith('/') ? `${base}${returnTo}` : returnTo;
  window.location.assign(target);
}
