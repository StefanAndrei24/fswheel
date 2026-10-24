import 'dart:async';

import 'package:flutter/material.dart';

import '../domain/release_round.dart';
import 'draw_wheel.dart';

class RoundSummaryCard extends StatelessWidget {
  const RoundSummaryCard({required this.round, super.key});

  final ReleaseRound round;

  @override
  Widget build(BuildContext context) {
    return Card(
      key: ValueKey('round-${round.id}'),
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  child: Text(
                    round.requiredLetter,
                    style: Theme.of(context).textTheme.titleLarge,
                  ),
                ),
                const SizedBox(width: 16),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Round ${round.sequence}',
                        style: Theme.of(context).textTheme.titleLarge,
                      ),
                      Text(round.prompt ?? 'No prompt configured'),
                    ],
                  ),
                ),
                Chip(label: Text(round.status)),
              ],
            ),
            const SizedBox(height: 20),
            Wrap(
              spacing: 24,
              runSpacing: 12,
              children: [
                _Detail(
                  label: 'Spin duration',
                  value: '${round.spinDurationMs / 1000} seconds',
                ),
                _Detail(
                  label: 'Deadline',
                  value: round.deadlineAtUtc == null
                      ? 'Not set'
                      : _format(round.deadlineAtUtc!),
                ),
                if (round.openedAtUtc != null)
                  _Detail(label: 'Opened', value: _format(round.openedAtUtc!)),
                if (round.lockedAtUtc != null)
                  _Detail(label: 'Locked', value: _format(round.lockedAtUtc!)),
              ],
            ),
            if (round.status == 'Spinning' || round.status == 'Completed') ...[
              const Divider(height: 32),
              _DrawStatus(round: round),
            ],
          ],
        ),
      ),
    );
  }

  static String _format(DateTime value) {
    final local = value.toLocal();
    String pad(int part) => part.toString().padLeft(2, '0');
    return '${local.year}-${pad(local.month)}-${pad(local.day)} ${pad(local.hour)}:${pad(local.minute)}';
  }
}

class _DrawStatus extends StatefulWidget {
  const _DrawStatus({required this.round});

  final ReleaseRound round;

  @override
  State<_DrawStatus> createState() => _DrawStatusState();
}

class _DrawStatusState extends State<_DrawStatus> {
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _startTimer();
  }

  @override
  void didUpdateWidget(covariant _DrawStatus oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.round.spinEndsAtUtc != widget.round.spinEndsAtUtc ||
        oldWidget.round.status != widget.round.status) {
      _startTimer();
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final round = widget.round;
    if (round.status == 'Completed') {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Center(child: DrawWheel(round: round)),
          Semantics(
            liveRegion: true,
            child: Row(
              children: [
                const Icon(Icons.emoji_events_outlined),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    round.winningName == null
                        ? 'Draw completed.'
                        : 'Winner: ${round.winningName}',
                    key: const ValueKey('draw-winner'),
                    style: Theme.of(context).textTheme.titleMedium,
                  ),
                ),
              ],
            ),
          ),
        ],
      );
    }

    final remaining = _remainingSeconds(round.spinEndsAtUtc);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Center(child: DrawWheel(round: round)),
        Row(
          children: [
            const SizedBox(
              width: 20,
              height: 20,
              child: CircularProgressIndicator(strokeWidth: 2),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                remaining > 0
                    ? 'Drawing… $remaining seconds remaining'
                    : 'Drawing… waiting for the server result',
                key: const ValueKey('draw-spinning-status'),
              ),
            ),
          ],
        ),
      ],
    );
  }

  void _startTimer() {
    _timer?.cancel();
    if (widget.round.status == 'Spinning') {
      _timer = Timer.periodic(const Duration(milliseconds: 33), (_) {
        if (mounted) {
          setState(() {});
        }
      });
    }
  }

  static int _remainingSeconds(DateTime? spinEndsAtUtc) {
    if (spinEndsAtUtc == null) {
      return 0;
    }
    final milliseconds = spinEndsAtUtc
        .toUtc()
        .difference(DateTime.now().toUtc())
        .inMilliseconds;
    return milliseconds <= 0 ? 0 : (milliseconds / 1000).ceil();
  }
}

class _Detail extends StatelessWidget {
  const _Detail({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: 190,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(label, style: Theme.of(context).textTheme.labelMedium),
          const SizedBox(height: 2),
          Text(value),
        ],
      ),
    );
  }
}
