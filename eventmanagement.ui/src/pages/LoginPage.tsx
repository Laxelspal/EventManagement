import { useCallback } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { resolvePostAuthRedirect } from '../components/auth/authRedirect'
import { LoginAuthForm } from '../components/auth/LoginAuthForm'

export function LoginPage() {
  const navigate = useNavigate()
  const location = useLocation()

  const handleSuccess = useCallback(() => {
    const redirectTo = resolvePostAuthRedirect(location.state)
    navigate(redirectTo, { replace: true })
  }, [location.state, navigate])

  return (
    <div className="mx-auto flex w-full max-w-md flex-col justify-center py-8 sm:py-12">
      <section className="rounded-2xl border border-line bg-surface p-6 shadow-xs transition-colors dark:border-line-dark dark:bg-surface-dark sm:p-8">
        <div className="mb-6 space-y-1.5">
          <h1 className="text-2xl font-semibold tracking-tight text-ink dark:text-ink-dark">
            Log In
          </h1>
          <p className="text-sm text-muted dark:text-muted-dark">
            Sign in to manage your event registrations and account.
          </p>
        </div>

        <LoginAuthForm formId="login-page-form" onSuccess={handleSuccess} />

        <p className="mt-6 border-t border-line pt-5 text-center text-sm text-muted dark:border-line-dark dark:text-muted-dark">
          Don&apos;t have an account?{' '}
          <Link
            to="/register"
            state={location.state}
            className="font-medium text-primary hover:underline dark:text-primary-dark"
          >
            Create an account
          </Link>
        </p>
      </section>
    </div>
  )
}
