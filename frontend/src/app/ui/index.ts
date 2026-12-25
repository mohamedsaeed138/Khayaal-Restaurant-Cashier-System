import { FormsModule } from '@angular/forms';
import { DialogFrame, Field } from './dialog';
import { Icon } from './icon';
import { Actions, Clear, Deleted, Export, List, Period, Pick, Search, Sort } from './list';

export const LIST_UI = [Actions, Clear, Deleted, Export, Icon, List, Period, Pick, Search, Sort] as const;
export const FORM_UI = [DialogFrame, Field, FormsModule, Icon] as const;
