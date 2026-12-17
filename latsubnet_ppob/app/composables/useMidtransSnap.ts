import type { WebhookConfigDto } from '~/composables/useApi'

declare global {
  interface Window {
    snap?: {
      pay: (
        snapToken: string,
        options?: {
          onSuccess?: () => void
          onPending?: () => void
          onError?: () => void
          onClose?: () => void
        }
      ) => void
    }
  }
}

export function useMidtransSnap() {
  function loadSnapScript(clientKey: string, isProd: boolean): Promise<void> {
    if (!import.meta.client) return Promise.resolve()
    if (window.snap) return Promise.resolve()

    const src = isProd
      ? 'https://app.midtrans.com/snap/snap.js'
      : 'https://app.sandbox.midtrans.com/snap/snap.js'

    return new Promise((resolve, reject) => {
      const existing = document.querySelector<HTMLScriptElement>('script[data-midtrans-snap="1"]')
      if (existing) {
        if (window.snap) {
          resolve()
          return
        }
        existing.addEventListener('load', () => resolve(), { once: true })
        existing.addEventListener('error', () => reject(new Error('Gagal memuat Midtrans Snap.')), { once: true })
        return
      }

      const script = document.createElement('script')
      script.src = src
      script.setAttribute('data-client-key', clientKey)
      script.setAttribute('data-midtrans-snap', '1')
      script.onload = () => resolve()
      script.onerror = () => reject(new Error('Gagal memuat Midtrans Snap.'))
      document.head.appendChild(script)
    })
  }

  async function payWithPopup(
    snapToken: string,
    webhookConfig: WebhookConfigDto | null,
    fallbackRedirectUrl?: string | null,
    onDone?: () => void | Promise<void>
  ) {
    try {
      await loadSnapScript(webhookConfig?.midtransClientKey || '', !!webhookConfig?.midtransIsProduction)
      if (!window.snap) throw new Error('Snap belum siap.')

      window.snap.pay(snapToken, {
        onSuccess: () => onDone?.(),
        onPending: () => onDone?.(),
        onError: () => onDone?.(),
        onClose: () => onDone?.()
      })
    } catch {
      if (fallbackRedirectUrl && import.meta.client) {
        window.location.href = fallbackRedirectUrl
      }
    }
  }

  return { payWithPopup }
}
