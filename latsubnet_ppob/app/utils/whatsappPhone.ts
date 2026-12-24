export const supportedWhatsAppCountries = [
  { name: 'Indonesia', callingCode: '62' },
  { name: 'Malaysia', callingCode: '60' },
  { name: 'Yaman', callingCode: '967' },
  { name: 'Arab Saudi', callingCode: '966' },
  { name: 'Mesir', callingCode: '20' }
] as const

export function toInternationalWhatsAppNumber(callingCode: string, value: string): string | null {
  let digits = value.replace(/\D/g, '')
  if (digits.startsWith('00')) digits = digits.slice(2)
  if (!digits) return null

  const explicitCountry = [...supportedWhatsAppCountries]
    .sort((left, right) => right.callingCode.length - left.callingCode.length)
    .find(country => digits.startsWith(country.callingCode) && digits.length > country.callingCode.length)
  if (explicitCountry) return `+${digits}`

  const nationalNumber = digits.startsWith('0') ? digits.slice(1) : digits
  return nationalNumber ? `+${callingCode}${nationalNumber}` : null
}

export function splitInternationalWhatsAppNumber(value: string): {
  callingCode: string
  localNumber: string
} | null {
  const digits = value.replace(/\D/g, '')
  const country = [...supportedWhatsAppCountries]
    .sort((left, right) => right.callingCode.length - left.callingCode.length)
    .find(candidate => digits.startsWith(candidate.callingCode))

  if (country) {
    return {
      callingCode: country.callingCode,
      localNumber: `0${digits.slice(country.callingCode.length)}`
    }
  }

  if (digits.startsWith('0')) {
    return { callingCode: '62', localNumber: digits }
  }

  return null
}
