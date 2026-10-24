import '../../../core/network/api_client.dart';
import '../domain/product_space.dart';
import 'product_space_repository.dart';

class ApiProductSpaceRepository implements ProductSpaceRepository {
  const ApiProductSpaceRepository(this._apiClient);

  final ApiClient _apiClient;

  @override
  Future<ProductSpaceList> list() async {
    final response = await _apiClient.get('/api/v1/projects');
    return ProductSpaceList.fromJson(_jsonObject(response.body));
  }

  @override
  Future<ProductSpace> create(String name) async {
    final response = await _apiClient.post(
      '/api/v1/projects',
      body: {'name': name},
    );
    return ProductSpace.fromJson(_jsonObject(response.body));
  }

  @override
  Future<ProductSpace> rename(ProductSpace productSpace, String name) =>
      _update(productSpace, {'name': name});

  @override
  Future<ProductSpace> archive(ProductSpace productSpace) =>
      _update(productSpace, {'isArchived': true});

  Future<ProductSpace> _update(
    ProductSpace productSpace,
    Map<String, Object> body,
  ) async {
    final response = await _apiClient.patch(
      '/api/v1/projects/${productSpace.id}',
      body: body,
      headers: {'If-Match': productSpace.etag},
    );
    return ProductSpace.fromJson(_jsonObject(response.body));
  }

  static Map<String, dynamic> _jsonObject(Object? value) {
    if (value is! Map<String, dynamic>) {
      throw const FormatException('Expected a JSON object from the API.');
    }

    return value;
  }
}
