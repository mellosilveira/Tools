import { tokenStore } from '@/api/httpClient';

const isBrowser = typeof window !== 'undefined';

export const appParams = {
  basePath: import.meta.env.VITE_BASE_PATH || '/legal/',
  apiBaseUrl: import.meta.env.VITE_API_BASE_URL || '',
  get token() {
    return tokenStore.getAccessToken();
  },
  get companyId() {
    return tokenStore.getCompanyId();
  },
  get fromUrl() {
    return isBrowser ? window.location.href : '';
  },
};
