import AsyncStorage from '@react-native-async-storage/async-storage';
import { createJSONStorage } from 'zustand/middleware';

/** Společné persistentní úložiště pro zustand stores (AsyncStorage; na webu localStorage). */
export const persistStorage = createJSONStorage(() => AsyncStorage);
