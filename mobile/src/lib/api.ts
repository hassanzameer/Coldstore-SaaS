import { apiBaseUrl } from './config'

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly code?: string,
  ) {
    super(message)
  }
}

/** Thrown when the request never reached the server (offline, DNS, timeout). Callers may queue the work. */
export class NetworkError extends Error {}

let token: string | null = null
export const setToken = (t: string | null) => {
  token = t
}

export async function api<T>(path: string, init: RequestInit = {}, timeoutMs = 15_000): Promise<T> {
  const headers: Record<string, string> = { accept: 'application/json', ...(init.headers as Record<string, string>) }
  if (init.body) headers['content-type'] = 'application/json'
  if (token) headers.authorization = `Bearer ${token}`

  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), timeoutMs)
  let res: Response
  try {
    res = await fetch(`${apiBaseUrl()}${path}`, { ...init, headers, signal: controller.signal })
  } catch (e) {
    throw new NetworkError(e instanceof Error ? e.message : 'Network request failed')
  } finally {
    clearTimeout(timer)
  }

  if (!res.ok) {
    let message = `Request failed (${res.status})`
    let code: string | undefined
    try {
      const problem = await res.json()
      message = problem.title ?? message
      code = problem.code
    } catch {
      /* not JSON */
    }
    throw new ApiError(res.status, message, code)
  }
  return res.status === 204 ? (undefined as T) : ((await res.json()) as T)
}
