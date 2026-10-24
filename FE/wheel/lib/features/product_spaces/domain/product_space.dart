class ProductSpace {
  const ProductSpace({
    required this.id,
    required this.name,
    required this.slug,
    required this.isArchived,
    required this.canManage,
    required this.etag,
    this.managerName,
  });

  factory ProductSpace.fromJson(Map<String, dynamic> json) {
    return ProductSpace(
      id: _requiredString(json, 'id'),
      name: _requiredString(json, 'name'),
      slug: _requiredString(json, 'slug'),
      isArchived: _requiredBool(json, 'isArchived'),
      canManage: _requiredBool(json, 'canManage'),
      etag: _requiredString(json, 'eTag'),
      managerName: json['managerName'] as String?,
    );
  }

  final String id;
  final String name;
  final String slug;
  final bool isArchived;
  final bool canManage;
  final String etag;
  final String? managerName;

  static String _requiredString(Map<String, dynamic> json, String key) {
    final value = json[key];
    if (value is! String || value.trim().isEmpty) {
      throw FormatException('Product space field "$key" is required.');
    }

    return value;
  }

  static bool _requiredBool(Map<String, dynamic> json, String key) {
    final value = json[key];
    if (value is! bool) {
      throw FormatException('Product space field "$key" is required.');
    }

    return value;
  }
}

class ProductSpaceList {
  const ProductSpaceList({required this.items, required this.canCreate});

  factory ProductSpaceList.fromJson(Map<String, dynamic> json) {
    final rawItems = json['items'];
    final canCreate = json['canCreate'];
    if (rawItems is! List || canCreate is! bool) {
      throw const FormatException('Invalid product space list contract.');
    }

    return ProductSpaceList(
      items: List.unmodifiable(
        rawItems.map(
          (item) => ProductSpace.fromJson(item as Map<String, dynamic>),
        ),
      ),
      canCreate: canCreate,
    );
  }

  final List<ProductSpace> items;
  final bool canCreate;
}
