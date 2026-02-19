import { Injectable, signal } from '@angular/core';

const SELECTED_TENDER_KEY = 'tabms.selected-tender-id';

@Injectable({ providedIn: 'root' })
export class TenderContextService {
  readonly selectedTenderId = signal<string | null>(this.readSelectedTenderId());

  setSelectedTenderId(tenderId: string | null): void {
    if (!tenderId) {
      localStorage.removeItem(SELECTED_TENDER_KEY);
      this.selectedTenderId.set(null);
      return;
    }

    localStorage.setItem(SELECTED_TENDER_KEY, tenderId);
    this.selectedTenderId.set(tenderId);
  }

  private readSelectedTenderId(): string | null {
    return localStorage.getItem(SELECTED_TENDER_KEY);
  }
}
