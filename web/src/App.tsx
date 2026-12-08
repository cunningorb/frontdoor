import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { SubmissionPanel } from './submissions/SubmissionPanel'

const queryClient = new QueryClient()

/** PROTOTYPE shell: shows the submission named in ?id=. The real app has routing, sign-in and layout. */
export default function App() {
  const id = new URLSearchParams(window.location.search).get('id')
  return (
    <QueryClientProvider client={queryClient}>
      {id ? <SubmissionPanel id={id} /> : <p>Add ?id= with a submission ID to the address.</p>}
    </QueryClientProvider>
  )
}
