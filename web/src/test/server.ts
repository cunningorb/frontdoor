import { setupServer } from 'msw/node'

/** A fake API for component tests. Each test describes the responses it needs with server.use(). */
export const server = setupServer()
