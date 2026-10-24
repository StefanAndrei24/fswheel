import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/network/http_api_client.dart';
import 'package:wheel/features/product_spaces/data/api_product_space_repository.dart';
import 'package:wheel/features/product_spaces/domain/product_space.dart';

void main() {
  test('loads the accessible product space collection', () async {
    final repository = ApiProductSpaceRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'GET');
          expect(request.url, Uri.parse('https://api.test/api/v1/projects'));
          return http.Response(
            jsonEncode({
              'items': [_productJson],
              'canCreate': true,
            }),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );

    final result = await repository.list();

    expect(result.canCreate, isTrue);
    expect(result.items.single.name, 'Payments');
    expect(result.items.single.canManage, isTrue);
  });

  test('sends the opaque ETag through If-Match when renaming', () async {
    final repository = ApiProductSpaceRepository(
      HttpApiClient(
        client: MockClient((request) async {
          expect(request.method, 'PATCH');
          expect(request.headers['If-Match'], '"version-1"');
          expect(jsonDecode(request.body), {'name': 'Payments Core'});
          return http.Response(
            jsonEncode({..._productJson, 'name': 'Payments Core'}),
            200,
          );
        }),
        config: AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
    );
    final productSpace = ProductSpace.fromJson(_productJson);

    final renamed = await repository.rename(productSpace, 'Payments Core');

    expect(renamed.name, 'Payments Core');
  });
}

const _productJson = <String, dynamic>{
  'id': 'project-1',
  'name': 'Payments',
  'slug': 'payments',
  'isArchived': false,
  'canManage': true,
  'eTag': '"version-1"',
};
