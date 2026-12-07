import styles from './AppLayout.module.css'

export function Footer() {
  return (
    <footer className={styles.footer}>
      © {new Date().getFullYear()} Event Management
    </footer>
  )
}
