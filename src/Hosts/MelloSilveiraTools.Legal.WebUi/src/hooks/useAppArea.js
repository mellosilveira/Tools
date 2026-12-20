import { useState, useEffect } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';

export function useAppArea() {
  const location = useLocation();
  const navigate = useNavigate();
  const [area, setArea] = useState(() =>
    location.pathname.startsWith('/training') ? 'estudos' : 'profissional'
  );

  useEffect(() => {
    if (location.pathname.startsWith('/training')) {
      setArea('estudos');
    } else if (!location.pathname.startsWith('/settings')) {
      setArea('profissional');
    }
  }, [location.pathname]);

  const switchArea = (newArea) => {
    if (newArea === area) return;
    setArea(newArea);
    if (newArea === 'estudos') {
      navigate('/training');
    } else {
      navigate('/');
    }
  };

  return { area, switchArea };
}
