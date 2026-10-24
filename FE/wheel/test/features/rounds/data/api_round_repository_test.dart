import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/network/http_api_client.dart';
import 'package:wheel/features/rounds/data/api_round_repository.dart';
import 'package:wheel/features/rounds/domain/release_round.dart';

void main() {
  test('loads the current round overview for a project', () async {
    final repository = ApiRoundRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'GET');
          expect(
            request.url,
            Uri.parse(
              'https://api.test/api/v1/projects/project-1/rounds/current',
            ),
          );
          return http.Response(
            jsonEncode({
              'activeRound': _roundJson,
              'suggestedLetter': 'B',
              'canManage': true,
            }),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final overview = await repository.getCurrent('project-1');

    expect(overview.activeRound!.status, 'Draft');
    expect(overview.suggestedLetter, 'B');
    expect(overview.canManage, isTrue);
  });

  test('sends ETags for configuration and lifecycle transitions', () async {
    final requests = <http.Request>[];
    final repository = ApiRoundRepository(
      HttpApiClient(
        client: MockClient((request) async {
          requests.add(request);
          return http.Response(jsonEncode(_roundJson), 200);
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );
    final round = ReleaseRound.fromJson(_roundJson);
    const configuration = RoundConfiguration(
      requiredLetter: 'B',
      prompt: 'Updated',
      spinDurationMs: 7000,
      deadlineAtUtc: null,
    );

    await repository.update(round, configuration);
    await repository.open(round);
    await repository.lock(round);
    await repository.cancel(round);
    await repository.startDraw(round, 'draw-key-1');

    expect(requests.map((request) => request.method), [
      'PATCH',
      'POST',
      'POST',
      'POST',
      'POST',
    ]);
    for (final request in requests.take(4)) {
      expect(request.headers['If-Match'], '"round-v1"');
    }
    expect(requests[1].url.path, '/api/v1/rounds/round-1/open');
    expect(requests[2].url.path, '/api/v1/rounds/round-1/lock');
    expect(requests[3].url.path, '/api/v1/rounds/round-1/cancel');
    expect(requests[4].url.path, '/api/v1/rounds/round-1/draw');
    expect(requests[4].headers['If-Match'], '"round-v1"');
    expect(requests[4].headers['Idempotency-Key'], 'draw-key-1');
  });

  test('loads one authoritative round state', () async {
    final repository = ApiRoundRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'GET');
          expect(request.url.path, '/api/v1/rounds/round-1/state');
          return http.Response(
            jsonEncode({
              'round': _roundJson,
              'stateVersion': 1,
              'candidateCount': 0,
              'submittedCount': 0,
              'eligibleCount': 0,
              'ownSubmission': null,
              'canSubmit': false,
              'canManage': true,
              'canDraw': false,
            }),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final state = await repository.getState('round-1');

    expect(state.round.id, 'round-1');
    expect(state.stateVersion, 1);
  });
}

const _roundJson = <String, dynamic>{
  'id': 'round-1',
  'productSpaceId': 'project-1',
  'sequence': 1,
  'requiredLetter': 'A',
  'prompt': 'Name the release',
  'status': 'Draft',
  'stateVersion': 1,
  'spinDurationMs': 5000,
  'deadlineAtUtc': null,
  'openedAtUtc': null,
  'lockedAtUtc': null,
  'cancelledAtUtc': null,
  'createdAtUtc': '2026-09-19T12:00:00Z',
  'updatedAtUtc': '2026-09-19T12:00:00Z',
  'canConfigure': true,
  'canOpen': true,
  'canLock': false,
  'canCancel': true,
  'eTag': '"round-v1"',
};
