import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/network/http_api_client.dart';
import 'package:wheel/features/submissions/data/api_submission_repository.dart';

void main() {
  test('uses the own-submission endpoints and contract', () async {
    final requests = <http.Request>[];
    final repository = ApiSubmissionRepository(
      HttpApiClient(
        client: MockClient((request) async {
          requests.add(request);
          if (request.method == 'GET') {
            return http.Response(
              jsonEncode({
                'submission': _submissionJson,
                'canSubmit': true,
                'readOnlyReason': null,
              }),
              200,
            );
          }
          if (request.method == 'PUT') {
            return http.Response(jsonEncode(_submissionJson), 200);
          }
          return http.Response('', 204);
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final state = await repository.getOwn('round-1');
    final saved = await repository.upsert('round-1', 'Aurora');
    await repository.upsert('round-1', 'Atlas', existingSubmissionId: saved.id);
    await repository.delete('round-1');

    expect(state.submission!.proposedName, 'Aurora');
    expect(state.canSubmit, isTrue);
    expect(saved.roundId, 'round-1');
    expect(requests.map((request) => request.method), [
      'GET',
      'PUT',
      'PUT',
      'DELETE',
    ]);
    expect(requests.map((request) => request.url.path).toSet(), {
      '/api/v1/rounds/round-1/submission',
    });
    expect(jsonDecode(requests[1].body), {
      'proposedName': 'Aurora',
      'existingSubmissionId': null,
    });
    expect(jsonDecode(requests[2].body), {
      'proposedName': 'Atlas',
      'existingSubmissionId': 'submission-1',
    });
  });

  test('loads manager participation without proposal text', () async {
    final repository = ApiSubmissionRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'GET');
          expect(request.url.path, '/api/v1/rounds/round-1/participation');
          return http.Response(
            jsonEncode({
              'roundId': 'round-1',
              'candidateCount': 1,
              'submittedCount': 1,
              'eligibleCount': 2,
              'participants': [
                {
                  'userId': 'user-1',
                  'displayName': 'Ada Lovelace',
                  'email': 'ada@example.test',
                  'role': 'Member',
                  'hasSubmitted': true,
                },
              ],
            }),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final summary = await repository.getParticipation('round-1');

    expect(summary.submittedCount, 1);
    expect(summary.eligibleCount, 2);
    expect(summary.participants.single.hasSubmitted, isTrue);
  });
}

const _submissionJson = <String, dynamic>{
  'id': 'submission-1',
  'roundId': 'round-1',
  'proposedName': 'Aurora',
  'createdAtUtc': '2026-09-19T12:00:00Z',
  'updatedAtUtc': '2026-09-19T12:00:00Z',
};
