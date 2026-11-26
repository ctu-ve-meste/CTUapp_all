import type { AkceDto } from '@/api/types';
import type { MapViewState } from '@/state/app';

export type MapCanvasProps = {
  akce: AkceDto[];
  dark: boolean;
  initialView: MapViewState;
  showUserLocation: boolean;
  onPinPress: (a: AkceDto) => void;
  onViewChange: (v: MapViewState) => void;
};
