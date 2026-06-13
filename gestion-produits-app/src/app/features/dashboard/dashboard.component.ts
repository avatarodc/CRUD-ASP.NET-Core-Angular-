import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { UserService } from '../../../core/services/user.service';
import { DashboardStats } from '../../../shared/models/user.model';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
})
export class DashboardComponent implements OnInit {
  stats  = signal<DashboardStats | null>(null);
  loading = signal(true);

  constructor(public auth: AuthService, private userService: UserService) {}

  ngOnInit() {
    if (this.auth.isAdmin()) {
      this.userService.getStats().subscribe({
        next: s  => { this.stats.set(s); this.loading.set(false); },
        error: () => this.loading.set(false)
      });
    } else {
      this.loading.set(false);
    }
  }
}
