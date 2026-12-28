# Vessel Commissioning Event Log Format

**Status:** consumer-owned format specification, version 1 proposal implemented only when matching code and golden fixtures exist.  
**Owner:** SingularityShipBuilder.  
**Primitive dependency:** FSM_Serialization supplies byte-stream contracts only.  
**Not a runtime snapshot:** this format stores commissioning facts, not an FSM_API definition, FSMHandle, context object, callbacks, host state, or arbitrary object graph.

## Purpose and authority

A commissioning session already captures an ordered sequence of captain, station, vessel, and helm facts. This format makes that sequence portable and replay-auditable without allowing the serialization package to define ShipBuilder semantics.

The format owner is ShipBuilder. FSM_Serialization owns only `IBinaryPackable`, `IBinaryUnpackable`, `IBinarySerializable`, `IBinaryStream`, and stream adapters. It does not provide universal field encoding, schema evolution, persistence, or transport.

## Version 1 byte layout

All fixed-width integers are little-endian. No alignment or padding is permitted. All text is UTF-8, strict (invalid sequences reject), and length-prefixed by an unsigned 16-bit byte count. Strings are not null-terminated.

| Field | Width | Rule |
|---|---:|---|
| Magic | 4 bytes | ASCII `SBCM` |
| Format version | UInt16 | Exactly `1`; unknown versions reject |
| Reserved flags | UInt16 | Must be zero |
| Session ID | 36 bytes | Canonical lower-case GUID `D` form, ASCII |
| Ship design ID | 36 bytes | Canonical lower-case GUID `D` form, ASCII |
| Ship design revision | Int32 | Positive |
| Propulsion revision | Int32 | Positive |
| Assembly design ID | 36 bytes | Canonical lower-case GUID `D` form, ASCII |
| Assembly design revision | Int32 | Positive |
| Event count | UInt32 | 1..4096 |
| Event records | variable | Exactly EventCount records, in sequence order |

Each event record is:

| Field | Width | Rule |
|---|---:|---|
| Sequence | Int32 | Exactly 1, 2, ... EventCount |
| Kind | UInt8 | Explicit stable tag from the table below; unknown tags reject |
| Occurred-at UTC ticks | Int64 | .NET UTC ticks, in `DateTime` valid range |
| Actor ID | UInt16 + bytes | UTF-8, 1..256 bytes, non-whitespace |
| Evidence-present | UInt8 | 0 = absent; 1 = present; other values reject |
| Evidence reference | UInt16 + bytes | Present only when flag is 1; UTF-8, 1..2048 bytes, non-whitespace |

The source pins are written once in the header because a session cannot change its selected engineering inputs. The unpacked event objects receive the header pins; the wire format does not redundantly repeat them per event.

### Stable event tags

| Tag | Event |
|---:|---|
| 1 | SessionStarted |
| 2 | CaptainApprovedCommissioning |
| 3 | CaptainDeclinedCommissioning |
| 4 | StationPermissionGranted |
| 5 | StationPermissionDenied |
| 6 | CaptainOrderedClampAuthorityTransfer |
| 7 | StationAcceptedClampAuthorityTransfer |
| 8 | VesselAcceptedClampAuthorityTransfer |
| 9 | ClampAuthorityTransferRejected |
| 10 | CaptainOrderedClampRelease |
| 11 | StationAcknowledgedClampRelease |
| 12 | VesselAcknowledgedClampRelease |
| 13 | HelmExecutedDeparture |

These numeric tags are protocol constants. C# enum ordinal values are not a wire contract and must never be serialized implicitly.

## Validation and failure contract

- Maximum complete payload: 1 MiB. Reject before allocating based on any untrusted length.
- Event count must be 1..4096. Every variable-length field is bounded as above.
- Reject bad magic, unsupported version, non-zero reserved flags, malformed/non-canonical GUIDs, invalid revisions, invalid UTF-8, invalid flags, unknown event tags, invalid timestamps, truncated fields, and trailing bytes.
- Require the exact contiguous sequence 1..N.
- Require event 1 to be SessionStarted. Reject SessionStarted in later positions.
- Reject any event kind that is not legal after the preceding event; validation replays the documented commissioning protocol without performing external side effects.
- Reject events after terminal states (Aborted, PermissionDenied, TransferRejected, Departed).
- Unpack requires a seekable `IBinaryStream` because the current primitive contract exposes `Position` and `Length` but no `CanSeek` capability. It checks the remaining length before parsing and rejects trailing bytes.
- Unpack must parse into temporary local values, validate the complete payload and event sequence, then replace the receiver's state. A failed unpack must not leave a partially replaced event log.
- No implicit repair, defaulting, unknown-field skipping, enum coercion, or migration occurs in v1.
- No checksum, signature, encryption, compression, persistence, or transport is implied. Those belong to higher layers and require their own threat model.

## Semantic scope

Included: session identity, immutable source revision pins, ordered event sequence, event kind, UTC occurrence time, actor identity, and optional evidence reference.

Excluded: live FSM_API handles/definitions, host scheduling, UI/scene state, crew/NPC state, microphone audio, player movement, external station/ship state, mutable propulsion telemetry, and inferred acknowledgements. A speech event may later be represented as a domain event, but raw microphone data is never part of this log.

The event log proves what this session recorded. It does not prove that an external actor actually performed an operation unless the corresponding evidence reference resolves to trustworthy evidence.

## Required tests before calling v1 supported

1. Golden byte fixture with a small deterministic session.
2. Round-trip preserving every semantic field and event order.
3. One-byte truncation at every field boundary and representative interior offsets.
4. Invalid magic, unknown version/tag, reserved flags, invalid GUID, invalid timestamp, and malformed UTF-8.
5. Zero/oversized counts, oversized strings, and payload over 1 MiB.
6. Duplicate, skipped, reordered, illegal-transition, and post-terminal events.
7. Trailing-byte rejection.
8. Failed unpack leaves the receiver unchanged.
9. Deterministic pack output for the same semantic event log.
10. Compatibility fixture policy: v1 readers reject unknown versions; future versions must define explicit readers rather than silently reinterpret v1.

## Relationship to FSM_API

The event log is durable domain history; it is not a serialization of the FSM runtime. ShipBuilder may use FSM_API to execute the commissioning lifecycle, with a caller-owned context and host-selected update cadence. FSM_API owns definitions, handles, transition evaluation, and supported lifecycle operations. ShipBuilder owns commissioning facts and the event-log format. No FSM_API runtime object is persisted by this contract.

Command-driven commissioning sessions use an FSM definition with manual process rate `0` and advance only their own `FSMHandle.Update(...)` after a validated command is staged. They must not call `FsmApi.Interaction.Update(processingGroup)` for this path: that operation advances every live instance in the shared group, allowing unrelated sessions to consume each other's pending commands. This is an instance-isolation requirement, not merely a test convenience.

See also:
- [FSM_Serialization domain inventory](https://github.com/TrentBest/TheSingularityWorkshop.FSM_Serialization/blob/development/docs/SERIALIZATION_DOMAIN.md)
- [FSM_Serialization test matrix](https://github.com/TrentBest/TheSingularityWorkshop.FSM_Serialization/blob/development/docs/TEST_MATRIX.md)
- [FSM_API consumer policy](https://github.com/TrentBest/FSM_API/issues/65)
- [ShipBuilder commissioning implementation](https://github.com/TrentBest/SingularityShipBuilder/blob/development/src/SingularityShipBuilder.Core/Commissioning/VesselCommissioningSession.cs)
