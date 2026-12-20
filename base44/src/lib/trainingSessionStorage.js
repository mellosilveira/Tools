const STORAGE_KEY = 'jurisvault_training_session';

export function saveTrainingSession(data) {
  localStorage.setItem(STORAGE_KEY, JSON.stringify(data));
}

export function loadTrainingSession() {
  const saved = localStorage.getItem(STORAGE_KEY);
  if (!saved) return null;
  try {
    return JSON.parse(saved);
  } catch {
    return null;
  }
}

export function clearTrainingSession() {
  localStorage.removeItem(STORAGE_KEY);
}
