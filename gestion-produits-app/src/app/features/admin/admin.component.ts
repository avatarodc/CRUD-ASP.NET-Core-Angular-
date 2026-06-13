import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { UserService } from '../../core/services/user.service';
import { DashboardStats, User } from '../../shared/models/user.model';

@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './admin.component.html',
  styleUrl: './admin.component.css'
})
export class AdminComponent implements OnInit {
  stats   = signal<DashboardStats | null>(null);
  users   = signal<User[]>([]);
  loading = signal(true);

  constructor(private userService: UserService) {}

  ngOnInit() {
    this.userService.getStats().subscribe((s: DashboardStats) => this.stats.set(s));
    this.userService.getAll(1, 100).subscribe((r: any) => {
      this.users.set(r.items);
      this.loading.set(false);
    });
  }

  get activeRate(): number {
    const s = this.stats();
    return s && s.total > 0 ? Math.round((s.active / s.total) * 100) : 0;
  }

  get adminRate(): number {
    const s = this.stats();
    return s && s.total > 0 ? Math.round((s.admins / s.total) * 100) : 0;
  }

  exportCsv() {
    const headers = ['ID', 'Prénom', 'Nom', 'Email', 'Rôle', 'Statut', 'Date inscription'];
    const rows = this.users().map(u => [
      u.id, u.firstName, u.lastName, u.email, u.role,
      u.isActive ? 'Actif' : 'Inactif',
      new Date(u.createdAt).toLocaleDateString('fr-FR')
    ]);

    const csv = [headers, ...rows].map(r => r.join(';')).join('\n');
    const blob = new Blob(['﻿' + csv], { type: 'text/csv;charset=utf-8;' });
    const url  = URL.createObjectURL(blob);
    const a    = document.createElement('a');
    a.href = url; a.download = `utilisateurs_${new Date().toISOString().slice(0, 10)}.csv`;
    a.click(); URL.revokeObjectURL(url);
  }
}
