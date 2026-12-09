import type {
  AttendanceItem,
  AttendanceQueryParams,
  CheckInAttendanceRequest,
  CheckOutAttendanceRequest,
  PagedAttendanceList,
} from '../types/api.types'
import { httpGet, httpPost } from './api/apiClient'

const BASE_PATH = '/api/attendance'

export const attendanceService = {
  checkIn(
    request: CheckInAttendanceRequest,
    signal?: AbortSignal,
  ): Promise<AttendanceItem> {
    return httpPost<AttendanceItem, CheckInAttendanceRequest>(
      `${BASE_PATH}/check-in`,
      request,
      { signal },
    )
  },

  checkOut(
    request: CheckOutAttendanceRequest,
    signal?: AbortSignal,
  ): Promise<AttendanceItem> {
    return httpPost<AttendanceItem, CheckOutAttendanceRequest>(
      `${BASE_PATH}/check-out`,
      request,
      { signal },
    )
  },

  getEventAttendance(
    eventId: string,
    query: AttendanceQueryParams = {},
    signal?: AbortSignal,
  ): Promise<PagedAttendanceList> {
    return httpGet<PagedAttendanceList>(
      `/api/events/${eventId}/attendance`,
      query,
      { signal },
    )
  },
}
