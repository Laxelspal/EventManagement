import { useCallback, useMemo, useRef, useState, type ReactNode } from 'react'
import {
  ToastContext,
  type ToastContextValue,
  type ToastItem,
  type ToastVariant,
} from './toastContext'

const DEFAULT_DURATION_MS = 4_000

const VARIANT_CLASSES: Record<ToastVariant, string> = {
  info: 'border-l-4 border-l-sky-600 bg-sky-50',
  success: 'border-l-4 border-l-green-600 bg-green-50',
  warning: 'border-l-4 border-l-amber-600 bg-amber-50',
  error: 'border-l-4 border-l-red-600 bg-red-50',
}

interface ToastProviderProps {
  children: ReactNode
}

export function ToastProvider({ children }: ToastProviderProps) {
  const [toasts, setToasts] = useState<ToastItem[]>([])
  const counterRef = useRef(0)

  const dismissToast = useCallback((id: string) => {
    setToasts((prev) => prev.filter((item) => item.id !== id))
  }, [])

  const showToast = useCallback(
    (message: string, variant: ToastVariant = 'info', durationMs = DEFAULT_DURATION_MS) => {
      counterRef.current += 1
      const id = `toast-${counterRef.current}`
      setToasts((prev) => [...prev, { id, message, variant }])

      if (durationMs > 0) {
        window.setTimeout(() => {
          dismissToast(id)
        }, durationMs)
      }
    },
    [dismissToast],
  )

  const value = useMemo<ToastContextValue>(
    () => ({ showToast, dismissToast }),
    [showToast, dismissToast],
  )

  return (
    <ToastContext.Provider value={value}>
      {children}
      <div
        className="fixed top-[72px] right-4 z-[1000] flex w-[calc(100vw-32px)] max-w-[360px] flex-col gap-2"
        role="region"
        aria-label="Notifications"
      >
        {toasts.map((toast) => (
          <div
            key={toast.id}
            className={`flex items-start justify-between gap-3 rounded-lg border border-slate-200 px-3.5 py-3 text-[13px] shadow-md ${VARIANT_CLASSES[toast.variant]}`}
            role="status"
          >
            <span>{toast.message}</span>
            <button
              type="button"
              className="border-0 bg-transparent px-0.5 text-base leading-none text-slate-500 hover:text-slate-900"
              onClick={() => dismissToast(toast.id)}
              aria-label="Dismiss notification"
            >
              ×
            </button>
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  )
}
