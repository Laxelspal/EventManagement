import styles from './ui.module.css'

interface SpinnerProps {
  label?: string
  centered?: boolean
  size?: 'md' | 'lg'
}

export function Spinner({ label, centered = false, size = 'md' }: SpinnerProps) {
  return (
    <div
      className={centered ? styles.spinnerCentered : styles.spinnerWrap}
      role="status"
      aria-live="polite"
    >
      <span
        className={`${styles.spinner} ${size === 'lg' ? styles.spinnerLg : ''}`}
        aria-hidden="true"
      />
      {label && <span>{label}</span>}
    </div>
  )
}
