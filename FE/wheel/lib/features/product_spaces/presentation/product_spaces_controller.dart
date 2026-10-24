import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/errors/api_problem.dart';
import '../../../core/network/network_providers.dart';
import '../data/api_product_space_repository.dart';
import '../data/product_space_repository.dart';
import '../domain/product_space.dart';
import 'product_spaces_state.dart';

final productSpaceRepositoryProvider = Provider<ProductSpaceRepository>((ref) {
  return ApiProductSpaceRepository(ref.watch(apiClientProvider));
});

final productSpacesControllerProvider =
    NotifierProvider<ProductSpacesController, ProductSpacesState>(
      ProductSpacesController.new,
    );

class ProductSpacesController extends Notifier<ProductSpacesState> {
  @override
  ProductSpacesState build() {
    unawaited(Future<void>.microtask(load));
    return const ProductSpacesLoading();
  }

  Future<void> load() async {
    if (!ref.mounted) return;
    state = const ProductSpacesLoading();
    try {
      final result = await ref.read(productSpaceRepositoryProvider).list();
      if (!ref.mounted) return;
      state = result.items.isEmpty
          ? ProductSpacesEmpty(canCreate: result.canCreate)
          : ProductSpacesData(result);
    } on ApiException catch (error) {
      if (!ref.mounted) return;
      state = error.problem.status == 403
          ? const ProductSpacesForbidden()
          : ProductSpacesFailure(error.problem.title);
    } on ApiNetworkException {
      if (!ref.mounted) return;
      state = const ProductSpacesOffline();
    } on Object {
      if (!ref.mounted) return;
      state = const ProductSpacesFailure('Product spaces could not be loaded.');
    }
  }

  Future<ProductSpaceMutationResult> create(String name) {
    return _mutate(
      () => ref.read(productSpaceRepositoryProvider).create(name),
      successMessage: 'Product space created.',
    );
  }

  Future<ProductSpaceMutationResult> rename(
    ProductSpace productSpace,
    String name,
  ) {
    return _mutate(
      () => ref.read(productSpaceRepositoryProvider).rename(productSpace, name),
      successMessage: 'Product space renamed.',
    );
  }

  Future<ProductSpaceMutationResult> archive(ProductSpace productSpace) {
    return _mutate(
      () => ref.read(productSpaceRepositoryProvider).archive(productSpace),
      successMessage: 'Product space archived.',
    );
  }

  Future<ProductSpaceMutationResult> _mutate(
    Future<ProductSpace> Function() operation, {
    required String successMessage,
  }) async {
    try {
      await operation();
      await load();
      return ProductSpaceMutationResult(
        ProductSpaceMutationStatus.success,
        successMessage,
      );
    } on ApiException catch (error) {
      if (error.problem.status == 409) {
        await load();
        return const ProductSpaceMutationResult(
          ProductSpaceMutationStatus.conflict,
          'The project changed. The latest version was loaded.',
        );
      }

      return ProductSpaceMutationResult(
        ProductSpaceMutationStatus.failure,
        error.problem.title,
      );
    } on ApiNetworkException {
      return const ProductSpaceMutationResult(
        ProductSpaceMutationStatus.failure,
        'The change could not be saved while offline.',
      );
    } on Object {
      return const ProductSpaceMutationResult(
        ProductSpaceMutationStatus.failure,
        'The change could not be saved.',
      );
    }
  }
}
