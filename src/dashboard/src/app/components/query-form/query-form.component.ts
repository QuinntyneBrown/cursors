import { Component, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  FormBuilder,
  FormGroup,
  ReactiveFormsModule,
  Validators,
  AbstractControl,
  ValidationErrors,
} from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatChipsModule } from '@angular/material/chips';

export interface QueryFormValue {
  uniqueIdentifiers: string[];
  startUst: string;
  endUst: string;
}

@Component({
  selector: 'app-query-form',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    MatFormFieldModule,
    MatSelectModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatChipsModule,
  ],
  templateUrl: './query-form.component.html',
  styleUrl: './query-form.component.scss',
})
export class QueryFormComponent {
  readonly querySubmit = output<QueryFormValue>();

  readonly availableIdentifiers: string[] = Array.from(
    { length: 50 },
    (_, i) => `SENSOR_${String(i + 1).padStart(3, '0')}`
  );

  readonly queryForm: FormGroup;

  constructor(private readonly fb: FormBuilder) {
    this.queryForm = this.fb.group(
      {
        uniqueIdentifiers: [[] as string[], [Validators.required, Validators.minLength(1)]],
        startDate: ['', Validators.required],
        startMs: [0, [Validators.required, Validators.min(0), Validators.max(999)]],
        endDate: ['', Validators.required],
        endMs: [0, [Validators.required, Validators.min(0), Validators.max(999)]],
      },
      { validators: [this.dateRangeValidator] }
    );
  }

  private dateRangeValidator(group: AbstractControl): ValidationErrors | null {
    const startDate = group.get('startDate')?.value;
    const startMs = group.get('startMs')?.value ?? 0;
    const endDate = group.get('endDate')?.value;
    const endMs = group.get('endMs')?.value ?? 0;

    if (!startDate || !endDate) {
      return null;
    }

    const start = new Date(startDate).getTime() + startMs;
    const end = new Date(endDate).getTime() + endMs;

    if (start >= end) {
      return { startAfterEnd: true };
    }

    const tenMinutesMs = 10 * 60 * 1000;
    if (end - start > tenMinutesMs) {
      return { rangeExceeded: true };
    }

    return null;
  }

  onSubmit(): void {
    if (this.queryForm.invalid) {
      this.queryForm.markAllAsTouched();
      return;
    }

    const { uniqueIdentifiers, startDate, startMs, endDate, endMs } = this.queryForm.value;

    const startDt = new Date(startDate);
    startDt.setMilliseconds(startMs);

    const endDt = new Date(endDate);
    endDt.setMilliseconds(endMs);

    this.querySubmit.emit({
      uniqueIdentifiers,
      startUst: startDt.toISOString(),
      endUst: endDt.toISOString(),
    });
  }

  prefillLastFiveMinutes(): void {
    const now = new Date();
    const fiveMinAgo = new Date(now.getTime() - 5 * 60 * 1000);

    const toLocalDatetime = (d: Date): string => {
      const pad = (n: number, w = 2) => String(n).padStart(w, '0');
      return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`;
    };

    this.queryForm.patchValue({
      startDate: toLocalDatetime(fiveMinAgo),
      startMs: fiveMinAgo.getMilliseconds(),
      endDate: toLocalDatetime(now),
      endMs: now.getMilliseconds(),
    });
  }
}
