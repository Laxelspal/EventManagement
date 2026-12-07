import { Link } from 'react-router-dom'
import { Button, EmptyState } from '../components/ui'

interface PlaceholderPageProps {
  title: string
  description: string
  showHomeLink?: boolean
}

export function PlaceholderPage({
  title,
  description,
  showHomeLink = false,
}: PlaceholderPageProps) {
  return (
    <EmptyState
      title={title}
      description={description}
      action={
        showHomeLink ? (
          <Link to="/events">
            <Button variant="primary" size="sm">
              Back to Events
            </Button>
          </Link>
        ) : undefined
      }
    />
  )
}
