# After5 API

JSON uses camelCase and enum strings. Pass `Authorization: Bearer <token>` to protected routes. Tokens are created only after OTP verification. Protected responses carry `Cache-Control: no-store`. Production denies development SMS and development seeding.

| Method   | Route                                 | Access                       | Purpose                                                       |
| -------- | ------------------------------------- | ---------------------------- | ------------------------------------------------------------- |
| GET      | `/api/config`                         | Public                       | Supported Hyderabad localities and subjects                   |
| POST     | `/api/auth/otp/request`               | Public, rate limited         | `{phone,name,role}`; return challenge ID                      |
| POST     | `/api/auth/otp/verify`                | Public, rate limited         | `{challengeId,code}`; return user and 15-minute access token  |
| GET      | `/api/me`                             | Signed in                    | Current account                                               |
| GET      | `/api/tutors`                         | Public                       | Approved public profiles; no private documents or addresses   |
| GET/POST | `/api/children`                       | Parent                       | List/enroll own children                                      |
| GET/PUT  | `/api/tutor/application`              | Tutor                        | Read/update own application; edits reset review               |
| POST     | `/api/tutor/documents`                | Tutor                        | Multipart `file`, `kind`, `idNumber`; quarantined upload      |
| GET/POST | `/api/requests`                       | Signed in / Parent           | List assigned requests or create one                          |
| PATCH    | `/api/requests/{id}/status`           | Owning parent/assigned tutor | Parent cancels; tutor accepts/declines pending requests       |
| GET      | `/api/requests/{id}/address`          | Assigned tutor               | Home address only after acceptance                            |
| GET/POST | `/api/requests/{id}/messages`         | Participants only            | Read/send lesson messages                                     |
| GET      | `/api/admin/applications`             | Admin                        | Review queue                                                  |
| POST     | `/api/admin/applications/{id}/review` | Admin                        | Approve/reject; latest ID and address proof must be Clean     |
| GET      | `/api/admin/documents/{id}/url`       | Admin                        | Audited five-minute read-only SAS; clean documents only       |
| POST     | `/api/events/malware-scan`            | Event Grid secret            | Process subscription validation and matching blob scan events |
| GET      | `/health/live`                        | Public                       | Process liveness                                              |
| GET      | `/health/ready`                       | Public                       | Database connectivity                                         |
| GET      | `/openapi/v1.json`                    | Development only             | Generated API specification                                   |

Home addresses and government IDs do not appear in public tutor DTOs. Parent child-list responses contain their own address only. Messages are text, rendered as React text nodes. An unauthorized request participant receives 404 to avoid disclosing record existence.

Request slots must be 30 minutes to 90 days in the future. Clients send ISO timestamps with a timezone; stored slots are normalized to UTC. A unique parent/tutor/child/slot key prevents accidental duplicate bookings. A database concurrency token prevents two conflicting state changes from silently overwriting one another.

Pagination is bounded to 200 tutor/request/application records and 500 messages per conversation in this initial release; cursor pagination and full conversation history should be added before larger-scale operations.
