export type Role = "Parent" | "Tutor" | "Admin";
export interface User {
  id: string;
  name: string;
  role: Role;
  phone: string;
  email?: string;
}
export interface Tutor {
  id: string;
  userId: string;
  name: string;
  subject: string;
  subjects: string[];
  grades: string;
  locality: string;
  city: string;
  experience: number;
  hourlyRate: number;
  bio: string;
  qualification: string;
  languages: string[];
  color: string;
  initials: string;
  verificationStatus: string;
  availability: string;
}
export interface Child {
  id: string;
  name: string;
  grade: string;
  board: string;
  subject: string;
  locality: string;
  address: string;
}
export interface LessonRequest {
  id: string;
  tutorId: string;
  tutorName: string;
  parentId: string;
  childId: string;
  childName: string;
  slot: string;
  message: string;
  status: "Pending" | "Accepted" | "Declined" | "Cancelled";
  createdAt: string;
}
export interface Message {
  id: string;
  requestId: string;
  senderId: string;
  senderName: string;
  body: string;
  createdAt: string;
}
export interface TutorApplication {
  id: string;
  name: string;
  subjects: string;
  grades: string;
  locality: string;
  address: string;
  qualification: string;
  experience: number;
  hourlyRate: number;
  languages: string;
  availability: string;
  status: string;
  documents: DocumentRecord[];
}
export interface DocumentRecord {
  id: string;
  fileName: string;
  kind: string;
  status: string;
}
