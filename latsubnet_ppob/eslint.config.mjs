// @ts-check
import withNuxt from './.nuxt/eslint.config.mjs'

export default withNuxt(
  {
    rules: {
      // Kelas CSS kustom yang didefinisikan di main.css — bukan kelas Tailwind; gunakan ignore glob
      'better-tailwindcss/no-unknown-classes': [
        'error',
        {
          ignore: ['^ppob-', '^table-wrapper$']
        }
      ],
      // Urutan konfigurasi Nuxt — disable karena urutan semantik lebih penting
      'nuxt/nuxt-config-keys-order': 'off'
    }
  }
)
