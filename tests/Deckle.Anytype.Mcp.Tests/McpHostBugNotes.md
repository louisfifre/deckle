# MCP host observability bug notes

## A failed tool call was an Informational line with no cause and no pairing

- Trigger: an MCP client calls a tool that fails (handler exception, input or output refused by the schema, unknown tool).
- Symptom: the log showed nothing. The single end line, `ToolCallFinished`, was Informational, so the always-on log dropped it. It carried the exception type only, no start event and no identifier, and the status and machine code of an Anytype API refusal were lost.
- Cause: one event served every outcome, and only the level of success.
- Violated invariant: a failure is a Warning or an Error with its step and error; lasting work pairs its start and end with one identifier.
- Fix: `ToolCallStarted` (Verbose) and the two ends share a `work_id`. A call that gave the client its answer, or that the client withdrew, ends in `ToolCallCompleted`; every other outcome ends in `ToolCallFailed` (Warning) with the exception type, the API status and the bounded machine code (`AnytypeV2Exception.LogCode`). The exception message still goes to the client in the tool result and never to the log.
- Recurrence cue: a tool failure that appears in the client transcript and not in the log.
- Guard: `McpObservabilityTests.AFailedToolCallReachesTheLogWithItsTypeStatusAndCodeAndNeverItsMessage` and `EveryToolCallEndsWithTheWorkIdOfItsStart`.
- Interpretation, not measured: the start stays Verbose because a call is short and the rate limiter bounds the volume (60 requests per minute and client); a call that never ends is therefore not visible in the log.

## A missing client token was a Verbose count

- Trigger: the vault holds no token for an MCP client when the environment variables are published.
- Symptom: that client is refused with `unknown-bearer` and nothing in the log says why.
- Cause: `TokenVariablesPublished` is Verbose whatever its `missing` count.
- Fix: `TokenVariablesMissing` (Warning) is written next to it when `missing > 0`.
- Guard: `ClientsWhoseTokenIsMissingFromTheVaultAreAWarningInTheLog`. The happy path of `MaterializeEnvironmentVariables` stays untested because it writes real User variables.

## A framework problem was a Warning once and Verbose forever

- Trigger: Kestrel or the MCP SDK reports the same Warning repeatedly (a client resetting connections, say).
- Symptom: the log shows the first occurrence and never says that it went on.
- Cause: `McpHostLogBridge` kept a count that only fed Verbose events.
- Fix: `HostInternalLogCounted` (Milestone) is written when the count reaches a power of ten and once more when the host's logging is disposed, if the count moved since.
- Guard: `AFrameworkProblemThatKeepsHappeningIsCountedInTheLog`, `AProblemThatHappenedOnceNeedsNoCountWhenTheHostCloses`.

## Starting a disposed host returned false without a word

- Trigger: `McpHttpHost.Start()` after `DisposeAsync()`.
- Symptom: `false`, and the log shows neither a start nor a failure.
- Cause: the disposed branch returned before any event.
- Fix: `HostStartRefused` (Warning, Milestone) with reason `disposed`.
- Guard: `StartingADisposedHostSaysWhyItDidNotStart`.

## A body past the limit sometimes read as a reset instead of a 413

- Trigger: an HTTP/1.1 client posts a body past `McpHttpHost.MaxRequestBodyBytes` to `/mcp` and streams it without awaiting `100 Continue`, as `HttpClient` does by default.
- Symptom: `HttpRequestException`, « An established connection was aborted by the software in your host machine », in place of the 413. Seen once in 41 merge-gate runs (29 November 2026); reproduced 48 times in 400 requests sent 8 at a time against one host.
- Cause: the host answers 413 on the announced `Content-Length` without reading the body, and the connection then closes with body bytes still unread. Windows answers unread bytes at close with a reset, which can reach the client before it reads the response. Observed: with `Expect: 100-continue` and an infinite continue timeout, the same loop gave 1000 answers out of 1000, all 413. Inferred, not traced in Kestrel's source: Kestrel declines to drain a body past its `MaxRequestBodySize` and closes the connection.
- Violated invariant: none in the host, whose refusal is the HTTP-standard one; the test sent a refused body and relied on timing to read the answer. The trap is commented at the 413 check in `McpHttpHost.ProtectEndpointAsync`.
- Fix: the test awaits `100 Continue` before sending the body, with no timeout, so the refused body never leaves the client.
- Recurrence cue: an intermittent « connection aborted » on a request whose answer the host gives before reading its body (413, and also 401 or 403 on a large body).
- Guard: `McpHttpHostTests.AClientAwaitingContinueLearnsItsBodyIsPastTheHostLimitWithoutSendingIt`.
