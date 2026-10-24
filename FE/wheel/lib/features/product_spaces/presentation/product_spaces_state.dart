import '../domain/product_space.dart';

sealed class ProductSpacesState {
  const ProductSpacesState();
}

final class ProductSpacesLoading extends ProductSpacesState {
  const ProductSpacesLoading();
}

final class ProductSpacesEmpty extends ProductSpacesState {
  const ProductSpacesEmpty({required this.canCreate});

  final bool canCreate;
}

final class ProductSpacesData extends ProductSpacesState {
  const ProductSpacesData(this.value);

  final ProductSpaceList value;
}

final class ProductSpacesFailure extends ProductSpacesState {
  const ProductSpacesFailure(this.message);

  final String message;
}

final class ProductSpacesForbidden extends ProductSpacesState {
  const ProductSpacesForbidden();
}

final class ProductSpacesOffline extends ProductSpacesState {
  const ProductSpacesOffline();
}

enum ProductSpaceMutationStatus { success, conflict, failure }

final class ProductSpaceMutationResult {
  const ProductSpaceMutationResult(this.status, this.message);

  final ProductSpaceMutationStatus status;
  final String message;
}
