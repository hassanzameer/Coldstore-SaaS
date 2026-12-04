const BASE_URL = import.meta.env.VITE_API_URL ?? ''

/** Error raised for any non-2xx response. `code` is the API's stable problem-details code when present. */
export class ApiError extends Error {
  readonly status: number
  readonly code?: string

  constructor(status: number, message: string, code?: string) {
    super(message)
    this.status = status
    this.code = code
  }
}

let token: string | null = null
let onUnauthorized: (() => void) | null = null

export function setAccessToken(value: string | null) {
  token = value
}

export function setUnauthorizedHandler(handler: (() => void) | null) {
  onUnauthorized = handler
}

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body && !headers.has('content-type')) headers.set('content-type', 'application/json')
  if (token) headers.set('authorization', `Bearer ${token}`)

  const res = await fetch(`${BASE_URL}${path}`, { ...init, headers })
  if (res.status === 401 && token) onUnauthorized?.()
  if (!res.ok) {
    let message = res.statusText || 'Request failed'
    let code: string | undefined
    try {
      const problem = await res.json()
      message = problem.title ?? message
      code = problem.code
      if (problem.errors) message = Object.values(problem.errors).flat().join(' ')
    } catch {
      /* not JSON */
    }
    throw new ApiError(res.status, message, code)
  }
  return res.status === 204 ? (undefined as T) : ((await res.json()) as T)
}
