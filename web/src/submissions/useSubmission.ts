import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { act, ApiFailure, getSubmission, type Step } from '../api/client'

/**
 * Loads one submission and takes actions on it. The server decides everything: the status, the
 * buttons (allowedActions) and whether an action is allowed. This hook only keeps the screen on
 * the latest version the server has sent.
 */
export function useSubmission(id: string) {
  const queryClient = useQueryClient()
  const key = ['submission', id]

  const query = useQuery({
    queryKey: key,
    queryFn: ({ signal }) => getSubmission(id, signal),
    // Only retry what might succeed next time. A 403 or 404 won't change by asking again.
    retry: (failures, error) =>
      failures < 2 && error instanceof ApiFailure && ['server', 'offline'].includes(error.error.kind),
  })

  const mutation = useMutation({
    mutationFn: (step: Step) => {
      if (!query.data) throw new Error('Nothing loaded to act on')
      return act(id, query.data.version, step)
    },
    // Every action answers with the new view, so the screen updates without another request.
    onSuccess: (latest) => queryClient.setQueryData(key, latest),
    // Someone else moved it on: fetch the latest so the person sees what changed before deciding.
    onError: (error) => {
      if (error instanceof ApiFailure && error.error.kind === 'changed') {
        void queryClient.invalidateQueries({ queryKey: key })
      }
    },
  })

  return { query, mutation }
}
