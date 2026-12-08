# Live video-download verification

Date: 2026-12-04

## Fixture

- Source: Wikimedia Commons API search result for `filetype:video incategory:CC-Zero`.
- Title: `Earth free oscillation torsional mode n=0 l=5 m=5 cutaway.webm`.
- License reported by the Commons API: CC0.
- Source URL: `https://upload.wikimedia.org/wikipedia/commons/0/06/Earth_free_oscillation_torsional_mode_n%3D0_l%3D5_m%3D5_cutaway.webm`.
- Reported original size: 127,416 bytes.

Wikimedia support is intentionally restricted to `commons.wikimedia.org` and `upload.wikimedia.org`; enabling this fixture did not enable the generic extractor for arbitrary hosts.

## API execution

Request:

```http
POST /api/v1/downloads
Content-Type: application/json

{
  "url": "https://upload.wikimedia.org/wikipedia/commons/0/06/Earth_free_oscillation_torsional_mode_n%3D0_l%3D5_m%3D5_cutaway.webm",
  "preset": "video"
}
```

Observed job ID: `0fca8393-aa71-4e05-a22a-c9aeae942e02`.

Observed state sequence: `Queued` → `Downloading` → `Processing` → `Completed`.

The result endpoint returned HTTP 200 with:

- `Content-Type: video/mp4`
- attachment filename `0fca8393aa714e05a22ac9aeae942e02.mp4`
- 127,498 bytes
- SHA-256 `528D440EC473EAC0902001724A2F086C37D2E85542F150F80BC07B5E6C849D5A`

`ffprobe` identified the result as `mov,mp4,m4a,3gp,3g2,mj2`, duration `2.857000` seconds, size `127498` bytes.

The retained development artifact is under the Git-ignored `data/downloads/` directory. This evidence proves the initial non-durable video flow, not the full Phase 2 MVP: restart recovery, progress, retention cleanup, SQLite, and MP3 remain pending.

## User-supplied X verification

A second live verification used the public X URL supplied by the project owner:

`https://x.com/tophiaslaydell/status/2122612135415144792`

- Job ID: `07cb493c-642d-441a-be9b-7e361c1545fe`
- Observed terminal state: `Completed`
- Result endpoint: HTTP 200 with `Content-Type: video/mp4`
- Size: 618,045 bytes
- SHA-256: `AF83094FAA21A361030A569200E3549053FB52CDDC62E6DD314E03E6DC7F2CDC`
- ffprobe: H.264 video, 1080 × 596; AAC audio; duration 7.546485 seconds

The retained artifact is `data/downloads/07cb493c642d441abe9b7e361c1545fe/media.mp4`. The source URL is recorded only as explicit live-test evidence; it is not persisted by the current job response contract or included in application logs.
