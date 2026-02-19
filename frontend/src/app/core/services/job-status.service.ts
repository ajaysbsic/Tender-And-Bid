import { Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';

import { TenderStageUpdate } from '../models/workflow.models';

@Injectable({ providedIn: 'root' })
export class JobStatusService {
  private readonly hubUrl = 'http://localhost:5000/hubs/job-status';
  private hubConnection: HubConnection | null = null;

  readonly connected = signal(false);
  readonly updates = signal<TenderStageUpdate[]>([]);

  async connect(): Promise<void> {
    if (this.hubConnection && this.hubConnection.state !== HubConnectionState.Disconnected) {
      return;
    }

    this.hubConnection = new HubConnectionBuilder()
      .withUrl(this.hubUrl)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    this.hubConnection.on('TenderStageUpdated', (payload: TenderStageUpdate) => {
      const next = [payload, ...this.updates()].slice(0, 50);
      this.updates.set(next);
    });

    this.hubConnection.onclose(() => {
      this.connected.set(false);
    });

    await this.hubConnection.start();
    this.connected.set(true);
  }

  async subscribeToTender(tenderId: string): Promise<void> {
    if (!this.hubConnection || this.hubConnection.state !== HubConnectionState.Connected) {
      await this.connect();
    }

    await this.hubConnection?.invoke('SubscribeToTender', tenderId);
  }

  async disconnect(): Promise<void> {
    if (!this.hubConnection) {
      return;
    }

    await this.hubConnection.stop();
    this.connected.set(false);
  }
}
