import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/errors/api_problem.dart';
import 'package:wheel/core/network/http_api_client.dart';

void main() {
  group('HttpApiClient', () {
    test('sends the session CSRF token with subsequent mutations', () async {
      final client = HttpApiClient(
        client: MockClient((request) async {
          if (request.method == 'GET') {
            return http.Response(
              '{}',
              200,
              headers: {'X-CSRF-TOKEN': 'session-token'},
            );
          }
          expect(request.headers['X-CSRF-TOKEN'], 'session-token');
          return http.Response('', 204);
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      );
      await client.get('/api/v1/me');
      await client.post('/api/v1/projects', body: {'name': 'Test'});
    });
    test('returns decoded JSON and ETag for a successful response', () async {
      final client = HttpApiClient(
        client: MockClient((request) async {
          expect(request.url, Uri.parse('https://api.test/api/v1/version'));
          expect(request.headers['Accept'], 'application/json');

          return http.Response(
            '{"version":"0.1.0"}',
            200,
            headers: {'ETag': '"version-1"'},
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      );

      final response = await client.get('/api/v1/version');

      expect(response.statusCode, 200);
      expect(response.body, {'version': '0.1.0'});
      expect(response.etag, '"version-1"');
    });

    test(
      'throws a parsed ProblemDetails error for a failed response',
      () async {
        final client = HttpApiClient(
          client: MockClient((request) async {
            return http.Response(
              '''
            {
              "type": "https://httpstatuses.com/409",
              "title": "Round state changed",
              "status": 409,
              "detail": "Refresh the round snapshot.",
              "code": "round_state_conflict",
              "traceId": "trace-123",
              "currentVersion": 7
            }
            ''',
              409,
              headers: {'content-type': 'application/problem+json'},
            );
          }),
          config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
        );

        await expectLater(
          client.post('/api/v1/rounds/round-1/spin'),
          throwsA(
            isA<ApiException>()
                .having((error) => error.problem.status, 'status', 409)
                .having(
                  (error) => error.problem.code,
                  'code',
                  'round_state_conflict',
                )
                .having(
                  (error) => error.problem.traceId,
                  'traceId',
                  'trace-123',
                )
                .having(
                  (error) => error.problem.extensions['currentVersion'],
                  'currentVersion',
                  7,
                ),
          ),
        );
      },
    );
  });
}
