import type { ApiError, SubmissionStatus } from '../api/client'

/**
 * What each status means, for people who don't work with code (page 04, "Plain words").
 * A Record over the generated type: if the API adds a status, this file stops compiling
 * until it has words for it.
 */
export const statusWords: Record<SubmissionStatus, string> = {
  submitted: 'Received',
  checking: 'Being checked',
  awaitingReview: 'Waiting for a person on the owning team to review it',
  inDevelopment: 'The owning team is working on it',
  awaitingSignOff: 'Waiting for the submitter to approve a change',
  approved: 'Approved, waiting to be published',
  published: 'Published',
  declined: 'Not going ahead',
  withdrawn: 'Withdrawn',
}

/** What went wrong, in words for the person in front of the screen. Never the server's message. */
export function problemWords(error: ApiError): string {
  switch (error.kind) {
    case 'invalid':
      return 'Please check the highlighted field.'
    case 'signedOut':
      return 'Your sign-in has expired. Sign in again to carry on.'
    case 'notAllowed':
      return "You can't do that on this submission."
    case 'notFound':
      return "We can't find this submission, or it hasn't been shared with you."
    case 'changed':
      return 'Someone updated this while you were looking. You are now seeing the latest version.'
    case 'offline':
      return "We couldn't reach Frontdoor. Check your connection, then try again."
    case 'server':
      return error.traceId
        ? `Something went wrong on our side. If it keeps happening, quote reference ${error.traceId}.`
        : 'Something went wrong on our side.'
  }
}
