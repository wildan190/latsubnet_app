export interface UserDto {
  id: string
  fullName: string
  email: string | null
  phoneNumber?: string | null
  role: 'Admin' | 'Buyer' | string
  balance: number
  isActive: boolean
  createdAt: string
}

export interface AuthResponseDto {
  token: string
  expiresAt: string
  user: UserDto
}

export interface OtpChallengeDto {
  challengeId: string
  expiresAt: string
  message: string
}

const TOKEN_KEY = 'latsubnet_jwt'
const USER_KEY = 'latsubnet_user'

export function useAuth() {
  const token = useState<string | null>('auth_token', () => null)
  const user = useState<UserDto | null>('auth_user', () => null)
  const initialized = useState<boolean>('auth_init', () => false)

  if (import.meta.client && !initialized.value) {
    initialized.value = true
    const savedToken = localStorage.getItem(TOKEN_KEY)
    const savedUser = localStorage.getItem(USER_KEY)
    if (savedToken) token.value = savedToken
    if (savedUser) {
      try {
        user.value = JSON.parse(savedUser) as UserDto
      } catch {
        localStorage.removeItem(USER_KEY)
      }
    }
  }

  const isAuthenticated = computed(() => !!token.value)
  const isAdmin = computed(() => user.value?.role === 'Admin')

  function setSession(res: AuthResponseDto) {
    token.value = res.token
    user.value = res.user
    if (import.meta.client) {
      localStorage.setItem(TOKEN_KEY, res.token)
      localStorage.setItem(USER_KEY, JSON.stringify(res.user))
    }
  }

  function logout() {
    token.value = null
    user.value = null
    if (import.meta.client) {
      localStorage.removeItem(TOKEN_KEY)
      localStorage.removeItem(USER_KEY)
    }
  }

  function authHeaders(): Record<string, string> {
    return token.value ? { Authorization: `Bearer ${token.value}` } : {}
  }

  async function refreshProfile() {
    if (!token.value) return
    try {
      const config = useRuntimeConfig()
      const fresh = await $fetch<UserDto>('/auth/me', {
        baseURL: config.public.apiBase,
        headers: authHeaders()
      })
      user.value = fresh
      if (import.meta.client) {
        localStorage.setItem(USER_KEY, JSON.stringify(fresh))
      }
    } catch (err: unknown) {
      // Token sudah tidak valid/kedaluwarsa → bersihkan sesi agar tidak menyisakan
      // status "login" palsu di localStorage.
      const e = err as { status?: number, statusCode?: number, response?: { status?: number } }
      if (e?.status === 401 || e?.statusCode === 401 || e?.response?.status === 401) {
        logout()
      }
    }
  }

  return {
    token,
    user,
    isAuthenticated,
    isAdmin,
    setSession,
    logout,
    authHeaders,
    refreshProfile
  }
}
