import { useEffect, type ReactNode } from 'react'
import { Button } from './Button'

interface ModalProps {
  open: boolean
  title: string
  onClose: () => void
  children: ReactNode
  footer?: ReactNode
  size?: 'md' | 'lg'
  closeDisabled?: boolean
}

export function Modal({
  open,
  title,
  onClose,
  children,
  footer,
  size = 'md',
  closeDisabled = false,
}: ModalProps) {
  useEffect(() => {
    if (!open) return

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !closeDisabled) {
        onClose()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [open, onClose, closeDisabled])

  if (!open) return null

  return (
    <div
      className="fixed inset-0 z-[900] flex items-center justify-center bg-slate-900/50 p-4"
      role="presentation"
      onClick={(event) => {
        if (event.target === event.currentTarget && !closeDisabled) {
          onClose()
        }
      }}
    >
      <div
        className={`flex max-h-[calc(100vh-32px)] w-full flex-col overflow-hidden rounded-xl bg-white shadow-xl ${
          size === 'lg' ? 'max-w-[720px]' : 'max-w-[520px]'
        }`}
        role="dialog"
        aria-modal="true"
        aria-label={title}
      >
        <div className="flex items-center justify-between border-b border-slate-200 px-[18px] py-3.5">
          <h2 className="m-0 text-base font-semibold text-slate-900">{title}</h2>
          <Button
            variant="ghost"
            size="sm"
            className="px-2 py-1 text-xl leading-none"
            onClick={onClose}
            disabled={closeDisabled}
            aria-label="Close modal"
          >
            ×
          </Button>
        </div>
        <div className="overflow-y-auto p-[18px]">{children}</div>
        {footer && (
          <div className="flex justify-end gap-2 border-t border-slate-200 bg-slate-100 px-[18px] py-3">
            {footer}
          </div>
        )}
      </div>
    </div>
  )
}
