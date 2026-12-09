import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
export function createChatConnection() {
  return new HubConnectionBuilder()
    .withUrl('/hubs/chat')
    .withAutomaticReconnect([0, 1000, 3000, 5000, 10000])
    .configureLogging(LogLevel.Warning)
    .build()
}
