import type { components } from './schema'

// schema.d.ts is generated from the API's OpenAPI document on every .NET build (npm run gen:api).
// If the API renames a field or adds a status, this app stops compiling until it catches up.
type Schemas = components['schemas']
export type SubmissionView = Schemas['SubmissionView']
export type SubmissionStatus = Schemas['SubmissionStatus']

/** What each on-screen action sends. Actions with no body send nothing. */
type Bodies = {
  approve: Schemas['ApproveRequest']
  requestChanges: Schemas['ReasonRequest']
  requestSignOff: Schemas['SignOffRequest']
  recordSignOff: Schemas['SignOffAnswer']
  decline: Schemas['ReasonRequest']
  publish: undefined
  withdraw: undefined
}
export type ScreenAction = keyof Bodies

/** One action with its body, checked by the compiler: { action: 'approve', body: { reviewedCommit } }. */
export type Step = {
  [A in ScreenAction]: Bodies[A] extends undefined ? { action: A } : { action: A; body: Bodies[A] }
}[ScreenAction]

const paths: Record<ScreenAction, string> = {
  approve: 'approve',
  requestChanges: 'request-changes',
  requestSignOff: 'request-sign-off',
  recordSignOff: 'sign-off',
  decline: 'decline',
  publish: 'publish',
  withdraw: 'withdraw',
}

/** A submission and the version it was read at (the ETag), sent back when acting on it. */
export type Versioned<T> = { data: T; version: string }

/**
 * Every way a call can fail, as the screen needs to know it. Status codes and error codes stay in
 * this file; components only ever see these kinds.
 */
export type ApiError =
  | { kind: 'invalid'; fields: Record<string, string[]> } // 400: show next to the fields
  | { kind: 'signedOut' } // 401
  | { kind: 'notAllowed' } // 403
  | { kind: 'notFound' } // 404: missing, or not shared with this person
  | { kind: 'changed' } // 409: someone else moved it on; reload and show the latest
  | { kind: 'server'; traceId?: string } // 5xx, or a bug such as a missing If-Match (428)
  | { kind: 'offline' } // The request never reached the API

export class ApiFailure extends Error {
  readonly error: ApiError

  constructor(error: ApiError) {
    super(`API call failed: ${error.kind}`)
    this.name = 'ApiFailure'
    this.error = error
  }
}

export function getSubmission(id: string, signal?: AbortSignal): Promise<Versioned<SubmissionView>> {
  return send(`/api/submissions/${encodeURIComponent(id)}`, { signal })
}

/** Takes one action. Sends the version on screen as If-Match, so it can only act on what the person saw. */
export function act(id: string, version: string, step: Step): Promise<Versioned<SubmissionView>> {
  const body = 'body' in step ? JSON.stringify(step.body) : undefined
  return send(`/api/submissions/${encodeURIComponent(id)}/${paths[step.action]}`, {
    method: 'POST',
    headers: { 'If-Match': version, ...(body && { 'Content-Type': 'application/json' }) },
    body,
  })
}

async function send(path: string, init: RequestInit): Promise<Versioned<SubmissionView>> {
  let response: Response
  try {
    response = await fetch(new URL(path, window.location.origin), init)
  } catch (e) {
    if (e instanceof DOMException && e.name === 'AbortError') throw e // React Query cancelled it; not an error
    throw new ApiFailure({ kind: 'offline' })
  }

  if (response.ok) {
    return { data: (await response.json()) as SubmissionView, version: response.headers.get('ETag') ?? '' }
  }
  throw new ApiFailure(await toError(response))
}

type Problem = { type?: string | null; traceId?: string; errors?: Record<string, string[]> }

async function toError(response: Response): Promise<ApiError> {
  const problem: Problem = await response.json().catch(() => ({}))
  switch (response.status) {
    case 400:
      return { kind: 'invalid', fields: problem.errors ?? {} }
    case 401:
      return { kind: 'signedOut' }
    case 403:
      return { kind: 'notAllowed' }
    case 404:
      return { kind: 'notFound' }
    case 409:
      return { kind: 'changed' } // changed, stale-commit or wrong-state: all fixed by showing the latest
    default:
      return { kind: 'server', traceId: problem.traceId }
  }
}
