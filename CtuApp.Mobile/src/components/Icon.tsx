import Svg, { Path } from 'react-native-svg';

/**
 * Vlastní sada ikon z redesignu (Icons.xaml): 24×24, tah 2, zaoblené konce, bez výplně.
 */
export const iconPaths = {
  diary: 'M12 3C13 6.5 17 8 17 13A5 5 0 0 1 7 13C7 10.5 8.3 9 9.6 8C9.6 10.2 10.6 11.4 12 11.6C11.5 8.4 11.2 5.6 12 3Z',
  shelf: 'M4.5 4V19 M9 4V19 M12.6 4.6L16.4 18.6 M19.5 4V19 M2.5 21H21.5',
  heart: 'M12 20C12 20 4 15.2 4 9.6A4.1 4.1 0 0 1 12 7.6A4.1 4.1 0 0 1 20 9.6C20 15.2 12 20 12 20Z',
  pin: 'M12 21C12 21 5.5 15 5.5 10A6.5 6.5 0 0 1 18.5 10C18.5 15 12 21 12 21Z M12 12.6A2.6 2.6 0 1 0 12 7.4A2.6 2.6 0 0 0 12 12.6Z',
  settings:
    'M12 15A3 3 0 1 0 12 9A3 3 0 0 0 12 15Z M10.3 3.5H13.7L14.2 6A6.6 6.6 0 0 1 15.9 7L18.3 6.2L20 9.1L18.1 10.8A6.6 6.6 0 0 1 18.1 13.2L20 14.9L18.3 17.8L15.9 17A6.6 6.6 0 0 1 14.2 18L13.7 20.5H10.3L9.8 18A6.6 6.6 0 0 1 8.1 17L5.7 17.8L4 14.9L5.9 13.2A6.6 6.6 0 0 1 5.9 10.8L4 9.1L5.7 6.2L8.1 7A6.6 6.6 0 0 1 9.8 6Z',
  search: 'M10.5 17.5A7 7 0 1 0 10.5 3.5A7 7 0 0 0 10.5 17.5Z M15.6 15.6L20.5 20.5',
  refresh: 'M19.5 12A7.5 7.5 0 1 1 17.3 6.7 M19.5 3.5V8H15',
  eye: 'M2.5 12C2.5 12 6 6 12 6C18 6 21.5 12 21.5 12C21.5 12 18 18 12 18C6 18 2.5 12 2.5 12Z M12 14.8A2.8 2.8 0 1 0 12 9.2A2.8 2.8 0 0 0 12 14.8Z',
  copy: 'M9 9H19V20H9Z M5.5 15.5V4.5H15',
  chevronR: 'M9.5 5.5L16 12L9.5 18.5',
  chevronL: 'M14.5 5.5L8 12L14.5 18.5',
  chevronD: 'M6 9.5L12 15.5L18 9.5',
  back: 'M19.5 12H5 M11 5.5L4.5 12L11 18.5',
  check: 'M5 12.5L9.6 17L19 7.5',
  plus: 'M12 5V19 M5 12H19',
  close: 'M6.5 6.5L17.5 17.5 M17.5 6.5L6.5 17.5',
  navigate: 'M3.5 10.8L20.5 3.5L13.2 20.5L11.2 12.8Z',
  external: 'M14 4H20V10 M20 4L11 13 M18 14V20H4V6H10',
  list: 'M9 6.5H20 M9 12H20 M9 17.5H20 M4.2 6.5H4.8 M4.2 12H4.8 M4.2 17.5H4.8',
  map: 'M9 4.5L3.5 6.5V19.5L9 17.5L15 19.5L20.5 17.5V4.5L15 6.5Z M9 4.5V17.5 M15 6.5V19.5',
  mail: 'M3.5 5.5H20.5V18.5H3.5Z M3.5 6L12 13L20.5 6',
  shield: 'M12 3.5L19.5 6.3V12C19.5 16.6 16.3 19.6 12 20.8C7.7 19.6 4.5 16.6 4.5 12V6.3Z',
  document: 'M6 3.5H14.5L18.5 7.5V20.5H6Z M14.5 3.5V7.5H18.5 M9 12H15.5 M9 16H15.5',
  trash: 'M4.5 7H19.5 M9.5 7V4.5H14.5V7 M6.5 7L7.5 20H16.5L17.5 7',
  drop: 'M12 3.5C12 3.5 18 9.8 18 14A6 6 0 0 1 6 14C6 9.8 12 3.5 12 3.5Z',
  bookClosed: 'M6 3.5H18V17.5H7.5A1.5 1.5 0 0 0 6 19V3.5Z M6 19A1.5 1.5 0 0 0 7.5 20.5H18V17.5',
  bookOpen: 'M12 6.5C9.8 5 6.8 4.5 3 4.5V18C6.8 18 9.8 18.5 12 20C14.2 18.5 17.2 18 21 18V4.5C17.2 4.5 14.2 5 12 6.5Z M12 6.5V20',
} as const;

export type IconName = keyof typeof iconPaths;

export function Icon({
  name,
  color,
  size = 24,
  strokeWidth = 2,
  fill,
}: {
  name: IconName;
  color: string;
  size?: number;
  strokeWidth?: number;
  fill?: string;
}) {
  return (
    <Svg width={size} height={size} viewBox="0 0 24 24">
      <Path
        d={iconPaths[name]}
        stroke={color}
        strokeWidth={strokeWidth}
        strokeLinecap="round"
        strokeLinejoin="round"
        fill={fill ?? 'none'}
      />
    </Svg>
  );
}
