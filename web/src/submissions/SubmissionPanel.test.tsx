import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it } from 'vitest'
import type { SubmissionView } from '../api/client'
import { server } from '../test/server'
import { SubmissionPanel } from './SubmissionPanel'

const id = '0193a5f0-0000-7000-8000-000000000001'
const one = `*/api/submissions/${id}`

/** A submission as the API sends it. Typed by the generated schema, so it can't drift from the API. */
function view(overrides: Partial<SubmissionView> = {}): SubmissionView {
  return {
    id,
    title: 'Discount approver',
    status: 'awaitingReview',
    currentCommit: '9f2c4e1',
    pendingSignOff: null,
    approvedCommit: null,
    allowedActions: ['approve', 'requestChanges', 'decline'],
    ...overrides,
  }
}

const withVersion = (body: SubmissionView, version: number) =>
  HttpResponse.json(body, { headers: { ETag: `"${version}"` } })

const problem = (status: number, extra: object = {}) =>
  HttpResponse.json({ status, ...extra }, { status, headers: { 'Content-Type': 'application/problem+json' } })

function renderPanel() {
  const client = new QueryClient()
  return render(
    <QueryClientProvider client={client}>
      <SubmissionPanel id={id} />
    </QueryClientProvider>,
  )
}

describe('SubmissionPanel', () => {
  it('shows only the actions the server allows', async () => {
    server.use(http.get(one, () => withVersion(view(), 1)))

    renderPanel()

    expect(await screen.findByText('Waiting for a person on the owning team to review it')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Approve' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Ask for changes' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Mark as published' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Withdraw my submission' })).not.toBeInTheDocument()
  })

  it('lets the submitter approve a change, sending the version they saw', async () => {
    const pending = view({
      status: 'awaitingSignOff',
      pendingSignOff: 'Round prices down, to match your stated rule',
      allowedActions: ['recordSignOff', 'withdraw'],
    })
    let sent: { ifMatch: string | null; body: unknown } | undefined
    server.use(
      http.get(one, () => withVersion(pending, 7)),
      http.post(`${one}/sign-off`, async ({ request }) => {
        sent = { ifMatch: request.headers.get('If-Match'), body: await request.json() }
        return withVersion(view({ status: 'inDevelopment', allowedActions: ['withdraw'] }), 8)
      }),
    )
    renderPanel()

    expect(await screen.findByText('Round prices down, to match your stated rule')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Approve change' }))

    expect(await screen.findByText('The owning team is working on it')).toBeInTheDocument()
    expect(sent).toEqual({ ifMatch: '"7"', body: { agreed: true, comment: null } })
    expect(screen.queryByRole('button', { name: 'Approve change' })).not.toBeInTheDocument()
  })

  it('explains when someone else changed it, then shows the latest version', async () => {
    let reads = 0
    server.use(
      http.get(one, () => {
        reads++
        return reads === 1
          ? withVersion(view(), 1)
          : withVersion(view({ status: 'inDevelopment', allowedActions: ['decline'] }), 2)
      }),
      http.post(`${one}/approve`, () => problem(409, { type: 'https://frontdoor.example/errors/changed' })),
    )
    renderPanel()

    await userEvent.click(await screen.findByRole('button', { name: 'Approve' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone updated this while you were looking')
    expect(await screen.findByText('The owning team is working on it')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Approve' })).not.toBeInTheDocument()
    expect(reads).toBe(2)
  })

  it("shows the API's field error under the box that sent it, and nowhere else", async () => {
    server.use(
      http.get(one, () => withVersion(view(), 1)),
      http.post(`${one}/request-changes`, () => problem(400, { errors: { reason: ['Keep it under 2,000 characters.'] } })),
    )
    renderPanel()

    const box = await screen.findByLabelText('What needs to change?')
    await userEvent.type(box, 'Remove the password from config.js')
    await userEvent.click(screen.getByRole('button', { name: 'Ask for changes' }))

    expect(await screen.findByText('Keep it under 2,000 characters.')).toBeInTheDocument()
    expect(box).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText("Why isn't this going ahead?")).not.toHaveAttribute('aria-invalid')
  })

  it("gives a reference to quote when the server fails, and never the server's own message", async () => {
    server.use(
      http.get(one, () => withVersion(view(), 1)),
      http.post(`${one}/approve`, () =>
        problem(500, { traceId: '00-4bf92f3577b34da6-01', detail: 'NullReferenceException at Submission.cs:212' }),
      ),
    )
    renderPanel()

    await userEvent.click(await screen.findByRole('button', { name: 'Approve' }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('quote reference 00-4bf92f3577b34da6-01')
    expect(alert).not.toHaveTextContent('NullReferenceException')
  })

  it("won't send an empty reason", async () => {
    server.use(http.get(one, () => withVersion(view(), 1)))
    renderPanel()

    const button = await screen.findByRole('button', { name: 'Decline' })
    expect(button).toBeDisabled()

    await userEvent.type(screen.getByLabelText("Why isn't this going ahead?"), '   ')
    expect(button).toBeDisabled()
  })

  it('tells someone without access that it is not there, without retrying', async () => {
    let reads = 0
    server.use(
      http.get(one, () => {
        reads++
        return problem(404)
      }),
    )
    renderPanel()

    expect(await screen.findByRole('alert')).toHaveTextContent("We can't find this submission")
    expect(reads).toBe(1)
  })
})
