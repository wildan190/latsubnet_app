export function useTopUpModal() {
  const isOpen = useState<boolean>('topup_modal_open', () => false)

  function openModal() {
    isOpen.value = true
  }

  function closeModal() {
    isOpen.value = false
  }

  return {
    isOpen,
    openModal,
    closeModal
  }
}
