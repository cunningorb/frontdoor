import { useId, useState, type FormEvent } from 'react'
import { ApiFailure, type ApiError, type ScreenAction, type Step } from '../api/client'
import { problemWords, statusWords } from './plainWords'
import { useSubmission } from './useSubmission'

/**
 * One submission, for whoever is looking: the submitter sees sign-off and withdraw, a reviewer sees
 * review actions. The component never decides who may do what. It shows a control for each action
 * in allowedActions, which the server works out from the same rules that enforce them.
 */
export function SubmissionPanel({ id }: { id: string }) {
  const { query, mutation } = useSubmission(id)

  if (query.isPending) return <p role="status">Loading…</p>
  if (query.isError) return <p role="alert">{problemWords(errorOf(query.error))}</p>

  const submission = query.data.data
  const can = (action: ScreenAction) => submission.allowedActions.includes(action)
  const run = (step: Step) => mutation.mutate(step)
  const busy = mutation.isPending

  // Field errors belong to the form that sent them, so two forms that both send "reason" don't share one.
  const failure = mutation.error ? errorOf(mutation.error) : null
  const fieldErrorFor = (action: ScreenAction, field: string) =>
    failure?.kind === 'invalid' && mutation.variables?.action === action ? failure.fields[field]?.[0] : undefined

  return (
    <section aria-labelledby="submission-title">
      <h1 id="submission-title">{submission.title}</h1>
      <p>{statusWords[submission.status]}</p>
      {failure && <p role="alert">{problemWords(failure)}</p>}

      {can('recordSignOff') && submission.pendingSignOff && (
        <SignOff
          change={submission.pendingSignOff}
          busy={busy}
          error={fieldErrorFor('recordSignOff', 'comment')}
          onAnswer={(agreed, comment) => run({ action: 'recordSignOff', body: { agreed, comment } })}
        />
      )}

      <div className="actions">
        {can('approve') && (
          // Sends the commit on screen, so an approval always names the code the reviewer saw.
          <button disabled={busy} onClick={() => run({ action: 'approve', body: { reviewedCommit: submission.currentCommit } })}>
            Approve
          </button>
        )}
        {can('publish') && (
          <button disabled={busy} onClick={() => run({ action: 'publish' })}>
            Mark as published
          </button>
        )}
        {can('withdraw') && (
          <button disabled={busy} onClick={() => run({ action: 'withdraw' })}>
            Withdraw my submission
          </button>
        )}
      </div>

      {can('requestChanges') && (
        <TextAction
          label="What needs to change?"
          button="Ask for changes"
          busy={busy}
          error={fieldErrorFor('requestChanges', 'reason')}
          onSubmit={(reason) => run({ action: 'requestChanges', body: { reason } })}
        />
      )}
      {can('requestSignOff') && (
        <TextAction
          label="What change needs the submitter's OK? Describe it in plain words."
          button="Ask for sign-off"
          busy={busy}
          error={fieldErrorFor('requestSignOff', 'change')}
          onSubmit={(change) => run({ action: 'requestSignOff', body: { change } })}
        />
      )}
      {can('decline') && (
        <TextAction
          label="Why isn't this going ahead?"
          button="Decline"
          busy={busy}
          error={fieldErrorFor('decline', 'reason')}
          onSubmit={(reason) => run({ action: 'decline', body: { reason } })}
        />
      )}
    </section>
  )
}

function SignOff(props: {
  change: string
  busy: boolean
  error?: string
  onAnswer: (agreed: boolean, comment: string | null) => void
}) {
  const [comment, setComment] = useState('')
  const commentId = useId()
  const answer = (agreed: boolean) => props.onAnswer(agreed, comment.trim() || null)

  return (
    <div className="sign-off">
      <h2>The owning team wants to make this change</h2>
      <blockquote>{props.change}</blockquote>
      <label htmlFor={commentId}>Anything to add? (optional)</label>
      <textarea id={commentId} value={comment} onChange={(e) => setComment(e.target.value)} />
      {props.error && <p className="field-error">{props.error}</p>}
      <button disabled={props.busy} onClick={() => answer(true)}>
        Approve change
      </button>
      <button disabled={props.busy} onClick={() => answer(false)}>
        Say no
      </button>
    </div>
  )
}

/** A required text box and a button, for actions that need a reason or a description. */
function TextAction(props: {
  label: string
  button: string
  busy: boolean
  error?: string
  onSubmit: (text: string) => void
}) {
  const [text, setText] = useState('')
  const fieldId = useId()
  const errorId = useId()

  const submit = (e: FormEvent) => {
    e.preventDefault()
    props.onSubmit(text.trim())
  }

  return (
    <form onSubmit={submit}>
      <label htmlFor={fieldId}>{props.label}</label>
      <textarea
        id={fieldId}
        value={text}
        onChange={(e) => setText(e.target.value)}
        aria-invalid={props.error ? true : undefined}
        aria-describedby={props.error ? errorId : undefined}
      />
      {props.error && (
        <p id={errorId} className="field-error">
          {props.error}
        </p>
      )}
      {/* Blank is caught here for speed; the API checks again, because Claude and scripts call it too. */}
      <button type="submit" disabled={props.busy || text.trim() === ''}>
        {props.button}
      </button>
    </form>
  )
}

function errorOf(error: unknown): ApiError {
  return error instanceof ApiFailure ? error.error : { kind: 'server' }
}
