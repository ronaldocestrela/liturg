package com.example.ui.components

import androidx.compose.animation.core.Spring
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.spring
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.example.data.model.BeadKind
import com.example.data.model.RosaryStep
import kotlin.math.PI
import kotlin.math.sin

@Composable
fun RosaryBeadArcVisualizer(
    step: RosaryStep,
    onTapAdvance: () -> Unit,
    modifier: Modifier = Modifier
) {
    val activeGold = MaterialTheme.colorScheme.secondary
    val activeBurgundy = MaterialTheme.colorScheme.primary
    val unvisitedBead = MaterialTheme.colorScheme.outline
    val chainColor = MaterialTheme.colorScheme.secondary.copy(alpha = 0.45f)
    val surfaceHighlight = MaterialTheme.colorScheme.surfaceContainerLowest

    val animatedPulse by animateFloatAsState(
        targetValue = if (step.aveIndexInDecade % 2 == 0) 1.0f else 1.15f,
        animationSpec = spring(stiffness = Spring.StiffnessMediumLow),
        label = "bead_pulse"
    )

    Column(
        modifier = modifier
            .fillMaxWidth()
            .semantics {
                contentDescription = "Visualizador de contas do terço: ${step.sectionLabel}"
            },
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        // 5-decade progress indicators
        Row(
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier.padding(bottom = 10.dp)
        ) {
            for (decade in 1..5) {
                val isDone = step.decadeNumber > decade
                val isCurrent = step.decadeNumber == decade
                Surface(
                    shape = MaterialTheme.shapes.extraLarge,
                    color = when {
                        isCurrent -> activeBurgundy
                        isDone -> activeGold
                        else -> MaterialTheme.colorScheme.surfaceVariant
                    },
                    modifier = Modifier.size(
                        width = if (isCurrent) 28.dp else 10.dp,
                        height = 10.dp
                    )
                ) {}
            }
        }

        // Tactile arched rosary bead canvas (tap anywhere on the arc to advance bead)
        Canvas(
            modifier = Modifier
                .fillMaxWidth()
                .height(92.dp)
                .clickable(
                    interactionSource = remember { MutableInteractionSource() },
                    indication = null,
                    onClick = onTapAdvance
                )
        ) {
            val horizontalPadding = 26.dp.toPx()
            val usableWidth = (size.width - horizontalPadding * 2).coerceAtLeast(1f)
            val baseY = size.height * 0.68f
            val archHeight = size.height * 0.36f

            // Total 11 beads on the decade arc: index 0 = Pater (large), indices 1..10 = Ave-Marias
            val totalNodes = 11
            val points = List(totalNodes) { i ->
                val t = i.toFloat() / (totalNodes - 1).toFloat()
                val x = horizontalPadding + t * usableWidth
                val y = baseY - sin(t * PI).toFloat() * archHeight
                Offset(x, y)
            }

            // Draw connecting golden chain curve
            val chainPath = Path().apply {
                moveTo(points.first().x, points.first().y)
                for (i in 1 until points.size) {
                    lineTo(points[i].x, points[i].y)
                }
            }
            drawPath(
                path = chainPath,
                color = chainColor,
                style = Stroke(width = 2.5.dp.toPx(), cap = StrokeCap.Round)
            )

            // Determine active index on the 11-node arc
            val activeIndex = when (step.beadKind) {
                BeadKind.INTRO_CROSS, BeadKind.MYSTERY_ANNOUNCE, BeadKind.DECADE_PATER -> 0
                BeadKind.INTRO_BEAD -> step.aveIndexInDecade.coerceIn(0, 3)
                BeadKind.DECADE_AVE -> step.aveIndexInDecade.coerceIn(1, 10)
                BeadKind.DECADE_GLORY, BeadKind.CLOSING -> 10
            }

            points.forEachIndexed { index, center ->
                val isPater = index == 0
                val isCurrent = index == activeIndex
                val isCompleted = index < activeIndex || step.beadKind == BeadKind.CLOSING

                val baseRadius = when {
                    isPater -> 10.dp.toPx()
                    isCurrent -> 9.5.dp.toPx()
                    else -> 6.8.dp.toPx()
                }

                // Luminous golden halo behind current bead
                if (isCurrent) {
                    val haloRadius = baseRadius * 2.15f * animatedPulse
                    drawCircle(
                        brush = Brush.radialGradient(
                            colors = listOf(
                                activeGold.copy(alpha = 0.42f),
                                activeGold.copy(alpha = 0.0f)
                            ),
                            center = center,
                            radius = haloRadius
                        ),
                        radius = haloRadius,
                        center = center
                    )
                }

                val beadFill = when {
                    isCurrent -> activeBurgundy
                    isCompleted -> activeGold
                    else -> unvisitedBead.copy(alpha = 0.72f)
                }

                // Outer metallic ring for Pater or Active bead
                if (isPater || isCurrent) {
                    drawCircle(
                        color = activeGold,
                        radius = baseRadius + 2.dp.toPx(),
                        center = center,
                        style = Stroke(width = 1.6.dp.toPx())
                    )
                }

                // Bead body
                drawCircle(
                    color = beadFill,
                    radius = baseRadius,
                    center = center
                )

                // Specular highlight to give sculpted wood/pearl feel
                drawCircle(
                    color = surfaceHighlight.copy(alpha = if (isCurrent || isCompleted) 0.45f else 0.25f),
                    radius = baseRadius * 0.34f,
                    center = Offset(center.x - baseRadius * 0.28f, center.y - baseRadius * 0.28f)
                )
            }
        }

        Spacer(modifier = Modifier.height(2.dp))
        Text(
            text = when (step.beadKind) {
                BeadKind.DECADE_AVE -> "Conta ${step.aveIndexInDecade} de 10 • Toque nas contas ou no botão abaixo"
                BeadKind.DECADE_PATER -> "Conta Grande • Pai-Nosso"
                BeadKind.MYSTERY_ANNOUNCE -> "Contemplação do Mistério"
                BeadKind.DECADE_GLORY -> "Encerramento da Dezena"
                BeadKind.CLOSING -> "Oração Final"
                else -> "Orações Iniciais"
            },
            style = MaterialTheme.typography.labelSmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
    }
}
