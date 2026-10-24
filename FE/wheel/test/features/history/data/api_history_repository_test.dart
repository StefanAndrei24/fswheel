import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/network/http_api_client.dart';
import 'package:wheel/features/history/data/api_history_repository.dart';

void main() {
  test('loads a paginated completed-round history', () async {
    final repository = ApiHistoryRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'GET');
          expect(request.url.path, '/api/v1/projects/project-1/history');
          expect(request.url.queryParameters, {'page': '2', 'pageSize': '10'});
          return http.Response(
            jsonEncode({
              'page': 2,
              'pageSize': 10,
              'totalCount': 11,
              'totalPages': 2,
              'items': [
                {
                  'roundId': 'round-1',
                  'sequence': 1,
                  'requiredLetter': 'A',
                  'prompt': 'Alpha release',
                  'stateVersion': 5,
                  'startedAtUtc': '2026-09-19T12:00:00Z',
                  'completedAtUtc': '2026-09-19T12:00:05Z',
                  'candidateCount': 2,
                  'winningName': 'Atlas',
                },
              ],
            }),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final page = await repository.getPage('project-1', page: 2, pageSize: 10);

    expect(page.totalCount, 11);
    expect(page.items.single.winningName, 'Atlas');
    expect(page.items.single.stateVersion, 5);
  });
}
