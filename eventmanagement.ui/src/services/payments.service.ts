import type {
  PagedPaymentList,
  PaymentItem,
  PaymentQueryParams,
  SimulatePaymentRequest,
} from '../types/api.types'
import { httpGet, httpPost } from './api/apiClient'

const BASE_PATH = '/api/payments'

export const paymentsService = {
  simulate(
    request: SimulatePaymentRequest,
    signal?: AbortSignal,
  ): Promise<PaymentItem> {
    return httpPost<PaymentItem, SimulatePaymentRequest>(
      `${BASE_PATH}/simulate`,
      request,
      { signal },
    )
  },

  getById(id: string, signal?: AbortSignal): Promise<PaymentItem> {
    return httpGet<PaymentItem>(`${BASE_PATH}/${id}`, undefined, { signal })
  },

  getByRegistrationId(
    registrationId: string,
    signal?: AbortSignal,
  ): Promise<PaymentItem[]> {
    return httpGet<PaymentItem[]>(
      `${BASE_PATH}/registrations/${registrationId}`,
      undefined,
      { signal },
    )
  },

  getMyPayments(
    query: PaymentQueryParams = {},
    signal?: AbortSignal,
  ): Promise<PagedPaymentList> {
    return httpGet<PagedPaymentList>(`${BASE_PATH}/my`, query, { signal })
  },
}
