interface SpinnerProps {
  label?: string
  centered?: boolean
  size?: 'md' | 'lg'
}

export function Spinner({ label, centered = false, size = 'md' }: SpinnerProps) {
  return (
    <div
      className={
        centered
          ? 'flex flex-col items-center justify-center gap-2.5 px-4 py-10 text-slate-500'
          : 'inline-flex items-center gap-2 text-slate-500'
      }
      role="status"
      aria-live="polite"
    >
      <span
        className={[
          'animate-spin rounded-full border-slate-200 border-t-blue-600',
          size === 'lg' ? 'h-8 w-8 border-[3px]' : 'h-5 w-5 border-[2.5px]',
        ].join(' ')}
        aria-hidden="true"
      />
      {label && <span>{label}</span>}
    </div>
  )
}
