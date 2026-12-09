export interface Session {
  userId: string
  nickname: string
  expiresAt: string
}
export interface Interest {
  id: number
  name: string
}
export interface Search {
  id: string
  status: 'searching'
  expanded: boolean
  startedAt: string
  canExpandAt: string
}
export interface Chat {
  id: string
  peerNickname: string
  status: 'active' | 'saved' | 'ended'
  startedAt: string
  endedAt: string | null
}
export interface Message {
  id: string
  chatId: string
  senderId: string
  text: string
  sentAt: string
}
export interface SaveRequest {
  id: string
  chatId: string
  initiatedById: string
  status: 'pending' | 'accepted' | 'declined' | 'cancelled'
  createdAt: string
  chatSaved: boolean
}
export type Reason = 'insults' | 'spam' | 'inappropriate_content' | 'other'
export type Screen = 'home' | 'interests' | 'search' | 'chat' | 'saved'
