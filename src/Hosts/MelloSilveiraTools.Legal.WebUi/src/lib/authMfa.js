import { authApi } from '@/api/authApi';

export async function loginWithMfa(email, password) {
  const result = await authApi.login({ username: email, password });
  if (result?.requiresMfa) {
    return { mfa_required: true, mfa_session_token: result.challengeToken };
  }
  return { access_token: result?.token };
}

export async function continueMfa(_result, returnTo = '/') {
  const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
  const query = new URLSearchParams({ from_url: returnTo }).toString();
  window.location.assign(`${base}/mfa?${query}`);
}

export async function loginWithSocial(provider, returnTo = '/oauth/callback') {
  const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
  const redirectUri = `${window.location.origin}${base}${returnTo.startsWith('/') ? returnTo : `/${returnTo}`}`;
  const auth = await authApi.external.authorize(provider, redirectUri);
  if (auth?.authorizationUrl) {
    window.location.assign(auth.authorizationUrl);
  }
}

export function loginWithGoogle(returnTo) {
  return loginWithSocial('google', returnTo);
}
