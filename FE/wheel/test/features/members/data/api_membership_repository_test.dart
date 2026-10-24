import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/network/http_api_client.dart';
import 'package:wheel/features/members/data/api_membership_repository.dart';

void main() {
  test('loads the current memberships for one project', () async {
    final repository = ApiMembershipRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'GET');
          expect(
            request.url,
            Uri.parse('https://api.test/api/v1/projects/project-1/members'),
          );
          return http.Response(
            jsonEncode({
              'items': [_membershipJson],
            }),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final result = await repository.list('project-1');

    expect(result.single.email, 'member@example.test');
    expect(result.single.isPending, isTrue);
  });

  test('uses project-scoped routes for all membership mutations', () async {
    final requests = <http.Request>[];
    final repository = ApiMembershipRepository(
      HttpApiClient(
        client: MockClient((request) async {
          requests.add(request);
          if (request.method == 'DELETE') {
            return http.Response('', 204);
          }
          return http.Response(jsonEncode(_membershipJson), 200);
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    await repository.add('project-1', 'member@example.test', 'Member');
    await repository.changeRole('project-1', 'membership-1', 'Manager');
    await repository.revoke('project-1', 'membership-1');

    expect(requests.map((request) => request.method), [
      'POST',
      'PATCH',
      'DELETE',
    ]);
    expect(jsonDecode(requests[0].body), {
      'email': 'member@example.test',
      'role': 'Member',
    });
    expect(jsonDecode(requests[1].body), {'role': 'Manager'});
    expect(
      requests[2].url.path,
      '/api/v1/projects/project-1/members/membership-1',
    );
  });
}

const _membershipJson = <String, dynamic>{
  'id': 'membership-1',
  'productSpaceId': 'project-1',
  'userId': null,
  'email': 'member@example.test',
  'displayName': null,
  'role': 'Member',
  'status': 'Pending',
  'createdAtUtc': '2026-09-19T09:00:00Z',
  'updatedAtUtc': '2026-09-19T09:00:00Z',
};
