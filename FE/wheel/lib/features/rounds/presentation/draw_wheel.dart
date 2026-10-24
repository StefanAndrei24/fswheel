import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../domain/release_round.dart';

class DrawWheel extends StatelessWidget {
  const DrawWheel({required this.round, super.key});

  final ReleaseRound round;

  @override
  Widget build(BuildContext context) {
    final start = round.startedAtUtc;
    final end = round.spinEndsAtUtc;
    final duration = start == null || end == null
        ? 1
        : end.difference(start).inMilliseconds;
    final elapsed = start == null
        ? 0
        : DateTime.now().toUtc().difference(start).inMilliseconds;
    final progress = round.status == 'Completed'
        ? 1.0
        : (elapsed / math.max(1, duration)).clamp(0.0, 1.0);
    final reducedMotion = MediaQuery.disableAnimationsOf(context);
    final rotation = reducedMotion
        ? 0.0
        : Curves.easeOutCubic.transform(progress) * math.pi * 12;
    final colors = Theme.of(context).colorScheme;
    return Semantics(
      label: round.status == 'Completed'
          ? 'Draw completed'
          : 'Drawing a release name',
      image: true,
      child: SizedBox(
        width: 230,
        height: 250,
        child: Stack(
          alignment: Alignment.center,
          children: [
            CustomPaint(
              size: const Size(220, 220),
              painter: _WheelPainter(
                count: round.candidateCount.clamp(2, 40),
                rotation: rotation,
                colors: [
                  colors.primary,
                  colors.tertiary,
                  colors.secondary,
                  colors.primaryContainer,
                ],
                outline: colors.surface,
              ),
            ),
            CircleAvatar(
              radius: 28,
              backgroundColor: colors.surface,
              child: Icon(
                round.status == 'Completed'
                    ? Icons.emoji_events
                    : Icons.casino_outlined,
                color: colors.primary,
                size: 30,
              ),
            ),
            Positioned(
              top: 0,
              child: Icon(
                Icons.arrow_drop_down,
                size: 44,
                color: colors.onSurface,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _WheelPainter extends CustomPainter {
  _WheelPainter({
    required this.count,
    required this.rotation,
    required this.colors,
    required this.outline,
  });
  final int count;
  final double rotation;
  final List<Color> colors;
  final Color outline;

  @override
  void paint(Canvas canvas, Size size) {
    final center = size.center(Offset.zero);
    final radius = size.shortestSide / 2;
    final rect = Rect.fromCircle(center: center, radius: radius);
    final sweep = math.pi * 2 / count;
    for (var index = 0; index < count; index++) {
      final angle = rotation + sweep * index - math.pi / 2;
      canvas.drawArc(
        rect,
        angle,
        sweep,
        true,
        Paint()..color = colors[index % colors.length],
      );
      canvas.drawLine(
        center,
        center + Offset(math.cos(angle), math.sin(angle)) * radius,
        Paint()
          ..color = outline
          ..strokeWidth = 2,
      );
    }
  }

  @override
  bool shouldRepaint(covariant _WheelPainter oldDelegate) =>
      oldDelegate.rotation != rotation ||
      oldDelegate.count != count ||
      oldDelegate.colors != colors;
}
