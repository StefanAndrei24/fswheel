import '../domain/product_space.dart';

abstract interface class ProductSpaceRepository {
  Future<ProductSpaceList> list();

  Future<ProductSpace> create(String name);

  Future<ProductSpace> rename(ProductSpace productSpace, String name);

  Future<ProductSpace> archive(ProductSpace productSpace);
}
