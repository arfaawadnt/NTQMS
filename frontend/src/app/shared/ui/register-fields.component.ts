import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { FormBuilder, FormControl, FormRecord, ReactiveFormsModule, Validators } from '@angular/forms';
import { I18nService } from '../../core/i18n.service';
import { RegisterField } from '../../core/models';

/** Longest value a single-line register field accepts; mirrors RegisterDefinition.MaxTextLength. */
const MAX_TEXT = 300;
/** Longest value a multi-line register field accepts; mirrors RegisterDefinition.MaxLongTextLength. */
const MAX_LONG_TEXT = 4000;

/**
 * One form control per field of a register, required where the register says
 * so, pre-filled from `values` when a record is being edited.
 */
export function registerControls(
  fb: FormBuilder, fields: readonly RegisterField[], values: Record<string, string> = {},
): FormRecord<FormControl<string>> {
  const record = fb.nonNullable.record<string>({});
  for (const field of fields) {
    const validators = field.required ? [Validators.required] : [];
    if (field.type === 'Text') { validators.push(Validators.maxLength(MAX_TEXT)); }
    if (field.type === 'LongText') { validators.push(Validators.maxLength(MAX_LONG_TEXT)); }
    record.addControl(field.key, fb.nonNullable.control(values[field.key] ?? '', validators));
  }

  return record;
}

/** The control values as the API takes them: a field left empty is sent as null. */
export function registerValues(record: FormRecord<FormControl<string>>): Record<string, string | null> {
  const values: Record<string, string | null> = {};
  for (const [key, value] of Object.entries(record.getRawValue())) {
    values[key] = value.trim() === '' ? null : value.trim();
  }

  return values;
}

/**
 * Draws the fields of a register as form inputs, by field type: one line of
 * text, free text, number, date, a choice from the field's list, or yes / no.
 * The labels come from the register's own definition in the reader's language.
 */
@Component({
  selector: 'qams-register-fields',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  template: `
    <div class="fields" [formGroup]="group()">
      @for (f of fields(); track f.key) {
        <div class="field" [class.wide]="f.type === 'LongText'">
          <label [attr.for]="'reg-field-' + f.key">
            {{ i18n.label(f.label, null) }}
            @if (!f.required) { <span class="muted">({{ i18n.t('common.optional') }})</span> }
          </label>
          @switch (f.type) {
            @case ('LongText') { <textarea rows="3" [id]="'reg-field-' + f.key" [formControlName]="f.key"></textarea> }
            @case ('Number') { <input type="number" step="any" [id]="'reg-field-' + f.key" [formControlName]="f.key" /> }
            @case ('Date') { <input type="date" [id]="'reg-field-' + f.key" [formControlName]="f.key" /> }
            @case ('Choice') {
              <select [id]="'reg-field-' + f.key" [formControlName]="f.key">
                <option value="">—</option>
                @for (c of f.choices; track c.value) { <option [value]="c.value">{{ i18n.label(c.label, null) }}</option> }
              </select>
            }
            @case ('YesNo') {
              <select [id]="'reg-field-' + f.key" [formControlName]="f.key">
                <option value="">—</option>
                <option value="true">{{ i18n.t('common.yes') }}</option>
                <option value="false">{{ i18n.t('common.no') }}</option>
              </select>
            }
            @default { <input [id]="'reg-field-' + f.key" [formControlName]="f.key" /> }
          }
        </div>
      }
    </div>
  `,
  styles: [`
    .fields { display: grid; grid-template-columns: 1fr 1fr; gap: .5rem 1rem; }
    .field.wide { grid-column: 1 / -1; }
    label { display: block; }
    @media (max-width: 640px) { .fields { grid-template-columns: 1fr; } }
  `],
})
export class RegisterFieldsComponent {
  readonly i18n = inject(I18nService);

  /** The register's fields, in display order. */
  readonly fields = input.required<readonly RegisterField[]>();
  /** The controls built by <code>registerControls</code> for the same fields. */
  readonly group = input.required<FormRecord<FormControl<string>>>();
}
