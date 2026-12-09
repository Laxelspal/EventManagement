import { describe, expect, it } from 'vitest'
import { resolveEventImageUrl } from '../../services/events.service'
import { MAX_EVENT_IMAGE_BYTES, validateEventImageFile } from './eventForm'

describe('event image validation & URL resolution', () => {
  it('accepts valid JPG, PNG, and WEBP files within size limit', () => {
    const pngFile = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'banner.png', {
      type: 'image/png',
    })
    const jpgFile = new File([new Uint8Array([0xff, 0xd8, 0xff])], 'cover.jpeg', {
      type: 'image/jpeg',
    })
    const webpFile = new File([new Uint8Array([0x52, 0x49, 0x46, 0x46])], 'hero.webp', {
      type: 'image/webp',
    })

    expect(validateEventImageFile(pngFile)).toBeUndefined()
    expect(validateEventImageFile(jpgFile)).toBeUndefined()
    expect(validateEventImageFile(webpFile)).toBeUndefined()
  })

  it('rejects unsupported extensions, empty files, and oversized files', () => {
    const exeFile = new File(['abc'], 'virus.exe', { type: 'application/octet-stream' })
    const emptyFile = new File([], 'empty.png', { type: 'image/png' })
    const bigFile = new File([new Uint8Array(MAX_EVENT_IMAGE_BYTES + 1)], 'huge.png', {
      type: 'image/png',
    })

    expect(validateEventImageFile(exeFile)).toMatch(/Only JPG, JPEG, PNG, and WEBP/i)
    expect(validateEventImageFile(emptyFile)).toMatch(/empty/i)
    expect(validateEventImageFile(bigFile)).toMatch(/5 MB/i)
  })

  it('resolves relative backend upload paths against VITE_API_BASE_URL', () => {
    expect(resolveEventImageUrl(null)).toBeNull()
    expect(resolveEventImageUrl('/uploads/events/abc.png')).toBe(
      'https://localhost:44330/uploads/events/abc.png',
    )
    expect(resolveEventImageUrl('https://cdn.example.com/pic.jpg')).toBe(
      'https://cdn.example.com/pic.jpg',
    )
  })
})
