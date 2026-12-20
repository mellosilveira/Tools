import React, { createContext, useState, useContext, useEffect, useCallback } from 'react';
import { authApi } from '@/api/authApi';
import { AUTH_UNAUTHORIZED_EVENT, MFA_REQUIRED_EVENT, tokenStore } from '@/api/httpClient';

const AuthContext = createContext();

const DEFAULT_MODULES = {
  enableEngineering: false,
  enableLegal: true,
  enableTraining: false,
  externalAuthProviders: [],
  useMockExternalAuth: false,
};

export const AuthProvider = ({ children }) => {
  const [user, setUser] = useState(null);
  const [isAuthenticated, setIsAuthenticated] = useState(false);
  const [isLoadingAuth, setIsLoadingAuth] = useState(true);
  const [isLoadingPublicSettings, setIsLoadingPublicSettings] = useState(true);
  const [authError, setAuthError] = useState(null);
  const [authChecked, setAuthChecked] = useState(false);
  const [mfaRequired, setMfaRequired] = useState(false);
  const [appPublicSettings, setAppPublicSettings] = useState(DEFAULT_MODULES);

  const checkUserAuth = useCallback(async () => {
    try {
      setIsLoadingAuth(true);
      const currentUser = await authApi.me();
      setUser(currentUser);
      setIsAuthenticated(true);
      setMfaRequired(false);
      setAuthError(null);
      setAuthChecked(true);
      return currentUser;
    } catch (error) {
      setUser(null);
      setIsAuthenticated(false);
      setAuthChecked(true);
      if (error?.status === 401 || error?.status === 403) {
        setAuthError({
          type: 'auth_required',
          message: error.message || 'Authentication required',
        });
      }
      return null;
    } finally {
      setIsLoadingAuth(false);
    }
  }, []);

  const checkAppState = useCallback(async () => {
    try {
      setIsLoadingPublicSettings(true);
      setAuthError(null);
      try {
        const publicConfig = await authApi.getPublicConfig();
        setAppPublicSettings(publicConfig);
      } catch {
        setAppPublicSettings(DEFAULT_MODULES);
      }

      if (tokenStore.getAccessToken()) {
        await checkUserAuth();
      } else {
        setUser(null);
        setIsAuthenticated(false);
        setIsLoadingAuth(false);
        setAuthChecked(true);
      }
    } finally {
      setIsLoadingPublicSettings(false);
    }
  }, [checkUserAuth]);

  useEffect(() => {
    checkAppState();
  }, [checkAppState]);

  useEffect(() => {
    const handleUnauthorized = () => {
      setUser(null);
      setIsAuthenticated(false);
    };
    const handleMfaRequired = () => {
      setMfaRequired(true);
    };
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, handleUnauthorized);
    window.addEventListener(MFA_REQUIRED_EVENT, handleMfaRequired);
    return () => {
      window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, handleUnauthorized);
      window.removeEventListener(MFA_REQUIRED_EVENT, handleMfaRequired);
    };
  }, []);

  const logout = useCallback((shouldRedirect = true) => {
    authApi.logout();
    setUser(null);
    setIsAuthenticated(false);
    setMfaRequired(false);

    if (shouldRedirect && typeof window !== 'undefined') {
      const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
      window.location.assign(`${base}/login`);
    }
  }, []);

  const navigateToLogin = useCallback(() => {
    if (typeof window !== 'undefined') {
      const base = (import.meta.env.VITE_BASE_PATH || '/legal/').replace(/\/+$/, '');
      window.location.assign(`${base}/login`);
    }
  }, []);

  const switchCompany = useCallback(
    async (companyId) => {
      await authApi.companies.switch(companyId);
      return checkUserAuth();
    },
    [checkUserAuth]
  );

  return (
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated,
        isLoadingAuth,
        isLoadingPublicSettings,
        authError,
        authChecked,
        mfaRequired,
        modules: appPublicSettings,
        appPublicSettings,
        logout,
        navigateToLogin,
        checkUserAuth,
        refreshUser: checkUserAuth,
        checkAppState,
        switchCompany,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = () => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
};
