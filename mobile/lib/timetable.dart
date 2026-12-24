import 'package:flutter/material.dart';

import 'shared.dart';
import 'ui.dart';

/// The colour the server gives a lesson's subject ("#2F7D5B"); the app's green when it gives none.
Color subjectColor(Json lesson) {
  final hex = lesson['color'];
  if (hex is! String || hex.length != 7) return brand;
  return Color(
    0xFF000000 | (int.tryParse(hex.substring(1), radix: 16) ?? 0x2F7FC1),
  );
}

/// A week's lessons as a table: one column for each day, one row for each period.
class TimetableGrid extends StatelessWidget {
  const TimetableGrid(this.lessons, {super.key});

  /// Each lesson has `day` (0 Sunday to 6 Saturday), `period`, `subject` and `class`.
  final List<Json> lessons;

  static const _periodWidth = 40.0;
  static const _minDayWidth = 62.0;
  static const _rowHeight = 80.0;

  @override
  Widget build(BuildContext context) {
    if (lessons.isEmpty) {
      return const EmptyView(
        'لا حصص في الجدول بعد.',
        icon: Icons.calendar_month_rounded,
      );
    }
    // Sunday to Thursday always; Saturday and Friday only when there is a lesson on them.
    final days = [
      for (final day in const [6, 0, 1, 2, 3, 4, 5])
        if ((day >= 0 && day <= 4) || lessons.any((l) => l['day'] == day)) day,
    ];
    final last = lessons
        .map((l) => l['period'] as int)
        .reduce((a, b) => a > b ? a : b);
    // Do not add an artificial seventh row: the dashboard's school setting
    // determines the number of periods, so the app should show only periods
    // that actually exist in the returned timetable.
    final periods = last;
    final todayIs = weekdayOf(today());
    final line = BorderSide(color: Colors.blueGrey.shade100);

    return LayoutBuilder(
      builder: (context, box) {
        // The days share the screen; on a narrow one the table scrolls sideways.
        final fit = (box.maxWidth - _periodWidth) / days.length;
        final dayWidth = fit < _minDayWidth ? _minDayWidth : fit;
        return SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Container(
            clipBehavior: Clip.antiAlias,
            decoration: BoxDecoration(
              color: Colors.white,
              borderRadius: BorderRadius.circular(18),
              border: Border.fromBorderSide(line),
            ),
            child: Table(
              defaultColumnWidth: FixedColumnWidth(dayWidth),
              columnWidths: const {0: FixedColumnWidth(_periodWidth)},
              border: TableBorder(horizontalInside: line, verticalInside: line),
              defaultVerticalAlignment: TableCellVerticalAlignment.fill,
              children: [
                TableRow(
                  decoration: const BoxDecoration(color: Color(0xFFEEF3F0)),
                  children: [
                    // The day names give the row its height; the corner fills it.
                    const _Head('الحصة', small: true),
                    for (final day in days)
                      TableCell(
                        verticalAlignment: TableCellVerticalAlignment.top,
                        child: _Head(weekdayName(day), today: day == todayIs),
                      ),
                  ],
                ),
                for (var period = 1; period <= periods; period++)
                  TableRow(
                    children: [
                      // The period's number gives the row its height; the lessons fill it.
                      TableCell(
                        verticalAlignment: TableCellVerticalAlignment.top,
                        child: Container(
                          height: _rowHeight,
                          color: const Color(0xFFEEF3F0),
                          alignment: Alignment.center,
                          child: Text(
                            '$period',
                            style: const TextStyle(
                              fontSize: 16,
                              fontWeight: FontWeight.w700,
                              color: brandDark,
                            ),
                          ),
                        ),
                      ),
                      for (final day in days)
                        _Cell(_at(day, period), today: day == todayIs),
                    ],
                  ),
              ],
            ),
          ),
        );
      },
    );
  }

  Json? _at(int day, int period) {
    for (final lesson in lessons) {
      if (lesson['day'] == day && lesson['period'] == period) return lesson;
    }
    return null;
  }
}

class _Head extends StatelessWidget {
  const _Head(this.text, {this.today = false, this.small = false});
  final String text;
  final bool today;
  final bool small;

  @override
  Widget build(BuildContext context) => Container(
    color: today ? brand : null,
    padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 2),
    alignment: Alignment.center,
    child: Text(
      text,
      maxLines: 1,
      overflow: TextOverflow.ellipsis,
      style: TextStyle(
        fontSize: small ? 11 : 13,
        fontWeight: FontWeight.w700,
        color: today ? Colors.white : brandDark,
      ),
    ),
  );
}

class _Cell extends StatelessWidget {
  const _Cell(this.lesson, {required this.today});
  final Json? lesson;
  final bool today;

  @override
  Widget build(BuildContext context) {
    if (lesson == null) {
      return Container(color: today ? brand.withValues(alpha: .05) : null);
    }
    final color = subjectColor(lesson!);
    return Semantics(
      label: '${lesson!['subject']}، ${lesson!['class']}',
      excludeSemantics: true,
      child: Container(
        margin: const EdgeInsets.all(3),
        padding: const EdgeInsets.symmetric(horizontal: 3, vertical: 5),
        decoration: BoxDecoration(
          color: color.withValues(alpha: today ? .24 : .14),
          borderRadius: BorderRadius.circular(9),
          border: BorderDirectional(start: BorderSide(color: color, width: 3)),
        ),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Text(
              lesson!['subject'] as String,
              maxLines: 2,
              textAlign: TextAlign.center,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 12,
                fontWeight: FontWeight.w700,
                color: brandDark,
                height: 1.25,
              ),
            ),
            const SizedBox(height: 2),
            Text(
              lesson!['class'] as String,
              maxLines: 2,
              textAlign: TextAlign.center,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(
                fontSize: 10.5,
                color: Colors.blueGrey.shade700,
                height: 1.2,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
