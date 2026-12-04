import AsyncStorage from '@react-native-async-storage/async-storage'
import { api, NetworkError } from './api'

const PREFIX = 'coldstore.cache.'

/**
 * GET with an offline fallback: successful responses are cached, and when the network is unreachable the last
 * cached copy is returned with `stale: true`. Server errors are never masked.
 */
export async function cachedGet<T>(path: string): Promise<{ data: T; stale: boolean }> {
  try {
    const data = await api<T>(path)
    AsyncStorage.setItem(PREFIX + path, JSON.stringify(data)).catch(() => undefined)
    return { data, stale: false }
  } catch (e) {
    if (!(e instanceof NetworkError)) throw e
    const raw = await AsyncStorage.getItem(PREFIX + path).catch(() => null)
    if (raw == null) throw e
    return { data: JSON.parse(raw) as T, stale: true }
  }
}
