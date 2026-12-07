import type { ReactNode } from 'react'

interface EmptyStateProps {
  title: string
  description?: string
  action?: ReactNode
}

export function EmptyState({ title, description, action }: EmptyStateProps) {
  return (
    <div className="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-slate-200 bg-white px-5 py-10 text-center">
      <h3 className="m-0 text-base font-semibold text-slate-900">{title}</h3>
      {description && (
        <p className="m-0 max-w-[400px] text-[13px] text-slate-500">{description}</p>
      )}
      {action}
    </div>
  )
}
