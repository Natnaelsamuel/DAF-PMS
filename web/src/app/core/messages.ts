export const messages = {
  en: {
    brand: 'DAF',
    title: 'Property Management System',
    language: 'አማርኛ',
  },
  am: {
    brand: 'DAF',
    title: 'የንብረት አስተዳደር ሥርዓት',
    language: 'English',
  },
} as const;

export type Language = keyof typeof messages;
