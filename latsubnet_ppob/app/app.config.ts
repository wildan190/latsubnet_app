export default defineAppConfig({
  ui: {
    colors: {
      primary: 'orange',
      secondary: 'yellow',
      neutral: 'taupe'
    },
    card: {
      defaultVariants: {
        variant: 'subtle'
      }
    },
    alert: {
      defaultVariants: {
        variant: 'subtle'
      }
    },
    empty: {
      defaultVariants: {
        variant: 'subtle'
      }
    },
    button: {
      compoundVariants: [
        {
          color: 'primary',
          variant: 'solid',
          class: 'shadow-md shadow-primary/30'
        }
      ]
    }
  }
})
