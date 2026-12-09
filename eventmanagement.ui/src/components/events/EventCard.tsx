import { memo, useState } from 'react'
import { Link } from 'react-router-dom'
import { DEFAULT_EVENT_IMAGE } from '../../assets/defaultImages'
import {
  hasEventOnlineUrl,
  resolveEventImageUrl,
} from '../../services/events.service'
import { EventStatusValues, type EventListItem } from '../../types/api.types'

const STATUS_BADGES: Record<number, { label: string; className: string }> = {
  [EventStatusValues.Draft]: {
    label: 'Draft',
    className: 'bg-slate-100 text-slate-700',
  },
  [EventStatusValues.Published]: {
    label: 'Published',
    className: 'bg-emerald-50 text-emerald-700',
  },
  [EventStatusValues.Cancelled]: {
    label: 'Cancelled',
    className: 'bg-red-50 text-red-700',
  },
  [EventStatusValues.Completed]: {
    label: 'Completed',
    className: 'bg-blue-50 text-blue-700',
  },
}

function formatDateTime(value?: string): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

function getSecondaryText(event: EventListItem): string {
  if (event.isOnline) {
    const venue = event.venueName?.trim()
    const hasCustomVenue = venue && venue.toLowerCase() !== 'online'
    const parts = [hasCustomVenue ? venue : null, event.categoryName?.trim()].filter(
      Boolean,
    )
    return parts.length > 0 ? parts.join(' · ') : 'Online event'
  }

  const location = [event.venueName?.trim(), event.city?.trim()]
    .filter(Boolean)
    .join(', ')
  if (location) {
    return location
  }

  return event.categoryName?.trim() || 'Location TBA'
}

interface EventCardProps {
  event: EventListItem
}

export const EventCard = memo(function EventCard({ event }: EventCardProps) {
  const [failedUrls, setFailedUrls] = useState<string[]>([])

  const title = event.title?.trim() || 'Untitled Event'
  const uploadedSrc = resolveEventImageUrl(event.imageUrl)
  const defaultSrc = hasEventOnlineUrl(event) ? DEFAULT_EVENT_IMAGE : null

  const candidateSrc =
    uploadedSrc && !failedUrls.includes(uploadedSrc)
      ? uploadedSrc
      : defaultSrc && !failedUrls.includes(defaultSrc)
        ? defaultSrc
        : null

  const statusBadge =
    STATUS_BADGES[event.status ?? EventStatusValues.Draft] ??
    STATUS_BADGES[EventStatusValues.Draft]
  const placeholderLetter = title.charAt(0).toUpperCase() || 'E'
  const secondaryText = getSecondaryText(event)
  const detailPath = event.id ? `/events/${event.id}` : '/events'

  const handleImageError = (failedSrc: string) => {
    setFailedUrls((prev) =>
      prev.includes(failedSrc) ? prev : [...prev, failedSrc],
    )
  }

  return (
    <article className="h-full">
      <Link
        to={detailPath}
        className="group flex h-full flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white text-slate-900 no-underline transition duration-200 hover:-translate-y-[3px] hover:no-underline hover:shadow-md focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600 motion-reduce:transition-none motion-reduce:hover:translate-y-0"
      >
        <div className="relative aspect-[16/10] w-full overflow-hidden bg-slate-100">
          {candidateSrc ? (
            <img
              src={candidateSrc}
              alt={title}
              loading="lazy"
              onError={() => handleImageError(candidateSrc)}
              className="h-full w-full object-cover"
            />
          ) : (
            <div
              aria-hidden="true"
              className="flex h-full w-full select-none flex-col items-center justify-center gap-1.5 bg-gradient-to-br from-slate-100 to-blue-50/70 text-slate-400"
            >
              <span className="text-4xl font-semibold text-slate-400">
                {placeholderLetter}
              </span>
              <span className="text-xs font-medium text-slate-400">
                No event image
              </span>
            </div>
          )}

          <span
            className={`absolute top-3 left-3 inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium shadow-sm ${statusBadge.className}`}
          >
            {statusBadge.label}
          </span>

          <span
            className={`absolute top-3 right-3 inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium shadow-sm ${
              event.isOnline
                ? 'bg-sky-50 text-sky-700'
                : 'border border-slate-200 bg-white text-slate-700'
            }`}
          >
            {event.isOnline ? 'Online' : 'In person'}
          </span>
        </div>

        <div className="flex flex-1 flex-col gap-1.5 p-4">
          <time
            dateTime={event.startAtUtc}
            className="text-xs font-semibold text-blue-600"
          >
            {formatDateTime(event.startAtUtc)}
          </time>

          <h2 className="m-0 line-clamp-2 text-[17px] leading-snug font-semibold text-slate-900 transition-colors group-hover:text-blue-600 motion-reduce:transition-none">
            {title}
          </h2>

          <p className="m-0 line-clamp-2 text-sm text-slate-500">
            {secondaryText}
          </p>
        </div>
      </Link>
    </article>
  )
})

export function EventCardSkeleton() {
  return (
    <div
      aria-hidden="true"
      className="flex h-full flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white"
    >
      <div className="aspect-[16/10] w-full animate-pulse bg-slate-100 motion-reduce:animate-none" />
      <div className="flex flex-1 flex-col gap-2.5 p-4">
        <div className="h-3.5 w-2/5 animate-pulse rounded bg-slate-200 motion-reduce:animate-none" />
        <div className="space-y-1.5">
          <div className="h-4 w-4/5 animate-pulse rounded bg-slate-200 motion-reduce:animate-none" />
          <div className="h-4 w-3/5 animate-pulse rounded bg-slate-200 motion-reduce:animate-none" />
        </div>
        <div className="h-3.5 w-2/3 animate-pulse rounded bg-slate-100 motion-reduce:animate-none" />
      </div>
    </div>
  )
}
