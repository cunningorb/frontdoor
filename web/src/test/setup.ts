import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterAll, afterEach, beforeAll } from 'vitest'
import { server } from './server'

beforeAll(() => server.listen({ onUnhandledFrame: 'error' })) // A request with no handler fails the test
afterEach(() => {
  cleanup()
  server.resetHandlers()
})
afterAll(() => server.close())
