import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/features/history/data/history_repository.dart';
import 'package:wheel/features/history/domain/project_history.dart';
import 'package:wheel/features/history/presentation/history_controller.dart';
import 'package:wheel/features/history/presentation/history_page.dart';

void main() {
  testWidgets('shows completed rounds and loads the next page', (tester) async {
    final repository = _HistoryRepository();
    await tester.pumpWidget(
      ProviderScope(
        overrides: [historyRepositoryProvider.overrideWithValue(repository)],
        child: const MaterialApp(home: HistoryPage(projectId: 'project-1')),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Round 2 · Borealis'), findsOneWidget);
    expect(find.text('Page 1 of 2'), findsOneWidget);

    await tester.tap(find.byTooltip('Next page'));
    await tester.pumpAndSettle();

    expect(repository.pages, [1, 2]);
    expect(find.text('Round 1 · Atlas'), findsOneWidget);
  });
}

class _HistoryRepository implements HistoryRepository {
  final pages = <int>[];

  @override
  Future<ProjectHistoryPage> getPage(
    String projectId, {
    required int page,
    required int pageSize,
  }) async {
    pages.add(page);
    final item = ProjectHistoryItem(
      roundId: 'round-$page',
      sequence: page == 1 ? 2 : 1,
      requiredLetter: page == 1 ? 'B' : 'A',
      stateVersion: 5,
      completedAtUtc: DateTime.utc(2026, 9, 19, 12),
      candidateCount: 2,
      winningName: page == 1 ? 'Borealis' : 'Atlas',
    );
    return ProjectHistoryPage(
      page: page,
      pageSize: pageSize,
      totalCount: 2,
      totalPages: 2,
      items: [item],
    );
  }
}
