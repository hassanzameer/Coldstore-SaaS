import Constants from 'expo-constants'

/**
 * API base URL. Set EXPO_PUBLIC_API_URL for real builds. In development, fall back to the machine running
 * Metro (same LAN IP the phone already reaches) on the API's default port.
 */
export function apiBaseUrl(): string {
  const fromEnv = process.env.EXPO_PUBLIC_API_URL
  if (fromEnv) return fromEnv.replace(/\/$/, '')
  const host = Constants.expoConfig?.hostUri?.split(':')[0]
  return `http://${host ?? 'localhost'}:5080`
}
