import { MenuItem } from './models';

/** The item's photo, or the original placeholder. */
export function photoUrl(item?: Pick<MenuItem, 'id' | 'photoName'>) { return item?.photoName ? `/api/menu/images/${item.id}/${item.photoName}` : 'brand/item-placeholder.webp'; }
